using DeskOSD.Core.Mccs;
using DeskOSD.Core.Models;
using DeskOSD.Core.Native;

namespace DeskOSD.Core.Services;

public sealed class DdcMonitorService : IMonitorService
{
    private const string UnsupportedDdcMessage =
        "This monitor did not respond to DDC/CI. Make sure DDC/CI is enabled in your monitor's on-screen menu (or note that built-in laptop panels do not support DDC/CI), then click Retry.";

    private readonly IDdcBackend _backend;
    private readonly TimeSpan _commandPacing;
    private readonly MonitorProfileDatabase _profileDatabase;
    private readonly SemaphoreSlim _stateLock = new(1, 1);
    private Dictionary<string, ManagedMonitor> _monitors = new(StringComparer.Ordinal);
    private bool _disposed;

    public DdcMonitorService(
        IDdcBackend backend,
        TimeSpan? commandPacing = null,
        MonitorProfileDatabase? profileDatabase = null)
    {
        _backend = backend ?? throw new ArgumentNullException(nameof(backend));
        _commandPacing = commandPacing ?? TimeSpan.FromMilliseconds(40);
        _profileDatabase = profileDatabase ?? MonitorProfileDatabase.Default;
    }

    public async Task<IReadOnlyList<MonitorInfo>> GetMonitorsAsync(CancellationToken cancellationToken = default)
    {
        await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ThrowIfDisposed();

            var oldMonitors = _monitors.Values.ToList();
            _monitors = new Dictionary<string, ManagedMonitor>(StringComparer.Ordinal);

            await DisposeManagedMonitorsAsync(oldMonitors).ConfigureAwait(false);

            var rawList = await Task.Run(_backend.EnumerateMonitors, cancellationToken).ConfigureAwait(false);
            var nameCounts = rawList
                .GroupBy(m => m.FriendlyName, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);

            var nameCounters = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var idCounters = new Dictionary<string, int>(StringComparer.Ordinal);
            var infos = new List<MonitorInfo>(rawList.Count);

            foreach (var raw in rawList)
            {
                var displayName = raw.FriendlyName;
                if (nameCounts.TryGetValue(raw.FriendlyName, out var total) && total > 1)
                {
                    var idx = nameCounters.TryGetValue(raw.FriendlyName, out var prev) ? prev + 1 : 1;
                    nameCounters[raw.FriendlyName] = idx;
                    displayName = $"{raw.FriendlyName} #{idx}";
                }

                var uniqueId = raw.Id;
                if (idCounters.TryGetValue(uniqueId, out var idCount))
                {
                    idCount++;
                    idCounters[uniqueId] = idCount;
                    uniqueId = $"{uniqueId}_{idCount}";
                }
                else
                {
                    idCounters[uniqueId] = 1;
                }

                var info = new MonitorInfo(
                    Id: uniqueId,
                    FriendlyName: displayName,
                    RawDescription: raw.RawDescription,
                    DeviceName: raw.DeviceName,
                    IsPrimary: raw.IsPrimary);

                var managed = new ManagedMonitor(
                    info,
                    new PhysicalMonitorHandle(raw.Handle, _backend),
                    new MonitorCommandQueue(_commandPacing, maxRetries: 2, retryDelay: _commandPacing));

                _monitors[uniqueId] = managed;
                infos.Add(info);
            }

            return infos;
        }
        finally
        {
            _stateLock.Release();
        }
    }

    public async Task<MonitorLoadResult> LoadMonitorFeaturesAsync(string monitorId, CancellationToken cancellationToken = default)
    {
        var managed = await GetManagedMonitorAsync(monitorId, cancellationToken).ConfigureAwait(false);

        var (capsSuccess, rawCapabilities) = await managed.Queue.EnqueueAsync(
            _ =>
            {
                var ok = _backend.TryGetCapabilitiesString(managed.Handle.Handle, out var caps);
                return (ok, caps);
            },
            isTransientFailure: r => !r.ok,
            cancellationToken: cancellationToken).ConfigureAwait(false);

        if (capsSuccess)
        {
            var parsed = MccsCapabilitiesParser.Parse(rawCapabilities);
            if (parsed.VcpCodes.Count > 0)
            {
                var features = await LoadFromCapabilitiesAsync(managed, parsed, cancellationToken).ConfigureAwait(false);
                var updated = managed.Info with
                {
                    CapabilitiesRaw = rawCapabilities,
                    ModelName = parsed.Model,
                    MccsVersion = parsed.MccsVersion,
                    SupportsDdcCi = true,
                    IsFallbackMode = false,
                    ErrorMessage = null
                };
                managed.Info = updated;
                return new MonitorLoadResult(updated, features);
            }
        }

        // Capabilities failed or yielded no VCP entries: fall back to safe probing
        var fallbackFeatures = await LoadViaFallbackProbingAsync(managed, cancellationToken).ConfigureAwait(false);
        if (fallbackFeatures.Count > 0)
        {
            var updated = managed.Info with
            {
                CapabilitiesRaw = capsSuccess ? rawCapabilities : null,
                SupportsDdcCi = true,
                IsFallbackMode = true,
                ErrorMessage = null
            };
            managed.Info = updated;
            return new MonitorLoadResult(updated, fallbackFeatures);
        }

        var unsupported = managed.Info with
        {
            CapabilitiesRaw = capsSuccess ? rawCapabilities : null,
            SupportsDdcCi = false,
            IsFallbackMode = false,
            ErrorMessage = UnsupportedDdcMessage
        };
        managed.Info = unsupported;
        return new MonitorLoadResult(unsupported, Array.Empty<VcpFeatureState>());
    }

    public async Task<VcpReadResult> ReadRawVcpAsync(string monitorId, byte vcpCode, CancellationToken cancellationToken = default)
    {
        var managed = await GetManagedMonitorAsync(monitorId, cancellationToken).ConfigureAwait(false);
        return await managed.Queue.EnqueueAsync(
            _ => _backend.GetVcpFeature(managed.Handle.Handle, vcpCode),
            isTransientFailure: r => !r.Success,
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    public async Task<bool> SetVcpAsync(
        string monitorId,
        byte vcpCode,
        ushort value,
        bool coalesce = false,
        CancellationToken cancellationToken = default)
    {
        var managed = await GetManagedMonitorAsync(monitorId, cancellationToken).ConfigureAwait(false);

        if (coalesce)
        {
            return await managed.Queue.EnqueueCoalescedWriteAsync(
                vcpCode,
                value,
                v => _backend.SetVcpFeature(managed.Handle.Handle, vcpCode, v),
                cancellationToken).ConfigureAwait(false);
        }

        return await managed.Queue.EnqueueAsync(
            _ => _backend.SetVcpFeature(managed.Handle.Handle, vcpCode, value),
            isTransientFailure: ok => !ok,
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    public async Task<bool> SaveCurrentSettingsAsync(string monitorId, CancellationToken cancellationToken = default)
    {
        var managed = await GetManagedMonitorAsync(monitorId, cancellationToken).ConfigureAwait(false);
        return await managed.Queue.EnqueueAsync(
            _ => _backend.SaveCurrentSettings(managed.Handle.Handle),
            isTransientFailure: ok => !ok,
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        List<ManagedMonitor> toDispose;
        await _stateLock.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            toDispose = _monitors.Values.ToList();
            _monitors.Clear();
        }
        finally
        {
            _stateLock.Release();
        }

        await DisposeManagedMonitorsAsync(toDispose).ConfigureAwait(false);
        _stateLock.Dispose();
    }

    private async Task<List<VcpFeatureState>> LoadFromCapabilitiesAsync(
        ManagedMonitor managed,
        ParsedCapabilities parsed,
        CancellationToken cancellationToken)
    {
        var features = new List<VcpFeatureState>();

        foreach (var (code, advertisedValues) in parsed.VcpCodes)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var def = MccsCatalog.GetDefinition(code);
            var isVendor = !MccsCatalog.IsKnownStandardCode(code);

            if (def.ControlKind == VcpControlKind.WriteOnly)
            {
                features.Add(new VcpFeatureState(
                    Code: code,
                    Name: def.Name,
                    Category: def.Category,
                    ControlKind: VcpControlKind.WriteOnly,
                    CurrentValue: 0,
                    MaxValue: 0,
                    IsReadable: false,
                    RequiresConfirmation: def.RequiresConfirmation,
                    ConfirmationMessage: def.ConfirmationMessage,
                    Options: Array.Empty<VcpOption>(),
                    IsVendorSpecific: isVendor,
                    IsFallbackUnverified: false,
                    DefaultWriteValue: def.DefaultWriteValue,
                    Description: def.Description,
                    IsProtocolInternal: def.IsProtocolInternal));
                continue;
            }

            var readResult = await managed.Queue.EnqueueAsync(
                _ => _backend.GetVcpFeature(managed.Handle.Handle, code),
                isTransientFailure: r => !r.Success,
                cancellationToken: cancellationToken).ConfigureAwait(false);

            var cleanedAdvertised = CleanAdvertisedValues(code, advertisedValues);
            var hasAdvertisedValues = cleanedAdvertised.Count > 0;

            var effectiveCurrent = readResult.Success ? readResult.CurrentValue : (ushort)0;
            if (readResult.Success && hasAdvertisedValues && cleanedAdvertised.All(v => v <= 0xFF) && effectiveCurrent > 0xFF)
            {
                // Some monitors include status flags in the high byte (SH) for 1-byte discrete codes
                var lowByte = (ushort)(effectiveCurrent & 0xFF);
                if (cleanedAdvertised.Contains(lowByte))
                {
                    effectiveCurrent = lowByte;
                }
            }

            VcpControlKind controlKind;
            IReadOnlyList<VcpOption> options;

            if (hasAdvertisedValues)
            {
                controlKind = VcpControlKind.NonContinuous;
                var optionList = cleanedAdvertised
                    .Select(v => new VcpOption(v, ResolveOptionLabel(parsed.Model, managed.Info.FriendlyName, code, v, cleanedAdvertised)))
                    .ToList();

                if (readResult.Success && optionList.All(o => o.Value != effectiveCurrent))
                {
                    optionList.Add(new VcpOption(
                        effectiveCurrent,
                        ResolveOptionLabel(parsed.Model, managed.Info.FriendlyName, code, effectiveCurrent, cleanedAdvertised)));
                }

                options = optionList;
            }
            else if (def.IsUniversalEnum)
            {
                controlKind = VcpControlKind.NonContinuous;
                var universalValues = def.KnownValues.Keys.OrderBy(k => k).ToList();
                options = universalValues
                    .Select(k => new VcpOption(k, ResolveOptionLabel(parsed.Model, managed.Info.FriendlyName, code, k, universalValues)))
                    .ToList();
            }
            else if (def.ControlKind == VcpControlKind.Continuous && readResult.Success && readResult.MaxValue > 0)
            {
                controlKind = VcpControlKind.Continuous;
                options = Array.Empty<VcpOption>();
            }
            else
            {
                controlKind = VcpControlKind.FallbackNumeric;
                options = Array.Empty<VcpOption>();
            }

            features.Add(new VcpFeatureState(
                Code: code,
                Name: def.Name,
                Category: def.Category,
                ControlKind: controlKind,
                CurrentValue: effectiveCurrent,
                MaxValue: readResult.Success ? readResult.MaxValue : (ushort)100,
                IsReadable: readResult.Success,
                RequiresConfirmation: def.RequiresConfirmation,
                ConfirmationMessage: def.ConfirmationMessage,
                Options: options,
                IsVendorSpecific: isVendor,
                IsFallbackUnverified: false,
                DefaultWriteValue: def.DefaultWriteValue,
                Description: def.Description,
                IsProtocolInternal: def.IsProtocolInternal));
        }

        return features;
    }

    private async Task<List<VcpFeatureState>> LoadViaFallbackProbingAsync(
        ManagedMonitor managed,
        CancellationToken cancellationToken)
    {
        var features = new List<VcpFeatureState>();

        foreach (var code in MccsCatalog.FallbackProbeCodes)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var readResult = await managed.Queue.EnqueueAsync(
                _ => _backend.GetVcpFeature(managed.Handle.Handle, code),
                isTransientFailure: r => !r.Success,
                cancellationToken: cancellationToken).ConfigureAwait(false);

            if (!readResult.Success)
            {
                continue;
            }

            var def = MccsCatalog.GetDefinition(code);
            VcpControlKind kind;
            IReadOnlyList<VcpOption> options;
            var isFallbackUnverified = false;

            if (def.ControlKind == VcpControlKind.Continuous)
            {
                kind = VcpControlKind.Continuous;
                options = Array.Empty<VcpOption>();
            }
            else if (def.IsUniversalEnum)
            {
                kind = VcpControlKind.NonContinuous;
                options = def.KnownValues
                    .OrderBy(kv => kv.Key)
                    .Select(kv => new VcpOption(kv.Key, MccsCatalog.FormatOptionLabel(code, kv.Key)))
                    .ToList();
            }
            else
            {
                // Monitor-dependent discrete codes (0x14, 0x60, 0xDC): never fabricate unverified dropdown ports/modes
                kind = VcpControlKind.FallbackNumeric;
                options = Array.Empty<VcpOption>();
                isFallbackUnverified = true;
            }

            features.Add(new VcpFeatureState(
                Code: code,
                Name: def.Name,
                Category: def.Category,
                ControlKind: kind,
                CurrentValue: readResult.CurrentValue,
                MaxValue: readResult.MaxValue == 0 ? (ushort)100 : readResult.MaxValue,
                IsReadable: true,
                RequiresConfirmation: def.RequiresConfirmation,
                ConfirmationMessage: def.ConfirmationMessage,
                Options: options,
                IsVendorSpecific: false,
                IsFallbackUnverified: isFallbackUnverified,
                DefaultWriteValue: def.DefaultWriteValue,
                Description: def.Description,
                IsProtocolInternal: def.IsProtocolInternal));
        }

        return features;
    }

    private async Task<ManagedMonitor> GetManagedMonitorAsync(string monitorId, CancellationToken cancellationToken)
    {
        await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ThrowIfDisposed();
            if (!_monitors.TryGetValue(monitorId, out var managed))
            {
                throw new KeyNotFoundException($"Monitor '{monitorId}' was not found. Refresh the monitor list.");
            }

            return managed;
        }
        finally
        {
            _stateLock.Release();
        }
    }

    private static async Task DisposeManagedMonitorsAsync(List<ManagedMonitor> monitors)
    {
        foreach (var m in monitors)
        {
            await m.Queue.DisposeAsync().ConfigureAwait(false);
            m.Handle.Dispose();
        }
    }

    private string ResolveOptionLabel(
        string? modelName,
        string? friendlyName,
        byte code,
        ushort value,
        IReadOnlyList<ushort> advertisedValues)
    {
        if (_profileDatabase.TryResolveOptionLabel(modelName, friendlyName, code, value, out var profileLabel))
        {
            return profileLabel;
        }

        // For generic monitors with a single User color slot (0x0B without 0x0C/0x0D), show "User"
        if (code == 0x14 && value == 0x0B && !advertisedValues.Contains((ushort)0x0C) && !advertisedValues.Contains((ushort)0x0D))
        {
            return "User";
        }

        return MccsCatalog.FormatOptionLabel(code, value);
    }

    private static IReadOnlyList<ushort> CleanAdvertisedValues(byte code, IReadOnlyList<ushort> rawValues)
    {
        if (code != 0x72 || rawValues.Count == 0)
        {
            return rawValues;
        }

        // Some monitors (e.g. Lenovo Legion) prepend MCCS 2.2a Gamma header bytes (like 0x05, 0xFB)
        // ahead of real single-byte Gamma values (0x00, 0x50=1.8, 0x64=2.0, 0x78=2.2, 0x8C=2.4, 0xA0=2.6).
        var hasStandardGammaPoints = rawValues.Any(v => v is >= 0x32 and <= 0xFA);
        if (!hasStandardGammaPoints)
        {
            return rawValues;
        }

        var cleaned = rawValues
            .Where(v => v == 0x00 || v is >= 0x32 and <= 0xFA)
            .Distinct()
            .OrderBy(v => v)
            .ToList();

        return cleaned.Count > 0 ? cleaned : rawValues;
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    private sealed class ManagedMonitor
    {
        public MonitorInfo Info { get; set; }
        public PhysicalMonitorHandle Handle { get; }
        public MonitorCommandQueue Queue { get; }

        public ManagedMonitor(MonitorInfo info, PhysicalMonitorHandle handle, MonitorCommandQueue queue)
        {
            Info = info;
            Handle = handle;
            Queue = queue;
        }
    }
}
