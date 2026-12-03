using DeskOSD.Core.Models;
using DeskOSD.Core.Native;
using DeskOSD.Core.Services;

namespace DeskOSD.Core.Tests;

public sealed class DdcMonitorServiceTests
{
    [Fact]
    public async Task GetMonitorsAsync_DuplicateFriendlyNames_DisambiguatesWithNumbersAndUniqueIds()
    {
        var backend = new FakeDdcBackend();
        backend.AddMonitor("mon-1", "DELL U2723QE", @"\\.\DISPLAY1", isPrimary: true, handle: new IntPtr(101));
        backend.AddMonitor("mon-2", "DELL U2723QE", @"\\.\DISPLAY2", isPrimary: false, handle: new IntPtr(102));

        await using var service = new DdcMonitorService(backend, TimeSpan.Zero);

        var monitors = await service.GetMonitorsAsync();

        Assert.Equal(2, monitors.Count);
        Assert.Equal("DELL U2723QE #1", monitors[0].FriendlyName);
        Assert.Equal("DELL U2723QE #2", monitors[1].FriendlyName);
        Assert.NotEqual(monitors[0].Id, monitors[1].Id);
    }

    [Fact]
    public async Task GetMonitorsAsync_CalledTwice_DestroysPreviousPhysicalMonitorHandles()
    {
        var backend = new FakeDdcBackend();
        backend.AddMonitor("mon-1", "LG UltraFine", @"\\.\DISPLAY1", isPrimary: true, handle: new IntPtr(201));

        await using var service = new DdcMonitorService(backend, TimeSpan.Zero);

        await service.GetMonitorsAsync();
        backend.ClearAndReplaceHandle("mon-1", new IntPtr(202));
        await service.GetMonitorsAsync();

        Assert.Contains(new IntPtr(201), backend.DestroyedHandles);
    }

    [Fact]
    public async Task LoadMonitorFeaturesAsync_WithValidCapabilities_CategorizesStandardAndVendorFeatures()
    {
        var backend = new FakeDdcBackend();
        var handle = new IntPtr(301);
        backend.AddMonitor(
            "mon-1",
            "DELL U2723QE",
            @"\\.\DISPLAY1",
            isPrimary: true,
            handle: handle,
            capabilities: "(prot(monitor)model(U2723QE)vcp(04 10 14(05 08) 60(0F 11) E0(00 01))mccs_ver(2.1))");
        backend.SetVcpState(handle, 0x10, current: 75, max: 100, isContinuous: true);
        backend.SetVcpState(handle, 0x14, current: 0x05, max: 0x0B, isContinuous: false);
        backend.SetVcpState(handle, 0x60, current: 0x11, max: 0x1B, isContinuous: false);
        backend.SetVcpState(handle, 0xE0, current: 0x01, max: 0x01, isContinuous: false);

        await using var service = new DdcMonitorService(backend, TimeSpan.Zero);
        var monitors = await service.GetMonitorsAsync();

        var loaded = await service.LoadMonitorFeaturesAsync(monitors[0].Id);

        Assert.True(loaded.Monitor.SupportsDdcCi);
        Assert.False(loaded.Monitor.IsFallbackMode);
        Assert.Equal("U2723QE", loaded.Monitor.ModelName);
        Assert.Equal("2.1", loaded.Monitor.MccsVersion);

        var brightness = Assert.Single(loaded.Features, f => f.Code == 0x10);
        Assert.Equal(VcpCategory.Display, brightness.Category);
        Assert.Equal(VcpControlKind.Continuous, brightness.ControlKind);
        Assert.Equal((ushort)75, brightness.CurrentValue);

        var colorPreset = Assert.Single(loaded.Features, f => f.Code == 0x14);
        Assert.Equal(VcpCategory.Color, colorPreset.Category);
        Assert.Equal(VcpControlKind.NonContinuous, colorPreset.ControlKind);
        Assert.Equal(2, colorPreset.Options.Count);

        var input = Assert.Single(loaded.Features, f => f.Code == 0x60);
        Assert.Equal(VcpCategory.InputAudio, input.Category);
        Assert.Equal(VcpControlKind.NonContinuous, input.ControlKind);
        Assert.True(input.RequiresConfirmation);
        Assert.Equal(2, input.Options.Count);

        var reset = Assert.Single(loaded.Features, f => f.Code == 0x04);
        Assert.Equal(VcpCategory.InputAudio, reset.Category);
        Assert.Equal(VcpControlKind.WriteOnly, reset.ControlKind);
        Assert.True(reset.RequiresConfirmation);

        var vendor = Assert.Single(loaded.Features, f => f.Code == 0xE0);
        Assert.Equal(VcpCategory.Advanced, vendor.Category);
        Assert.True(vendor.IsVendorSpecific);
        Assert.Equal(2, vendor.Options.Count);
    }

    [Fact]
    public async Task LoadMonitorFeaturesAsync_WhenCapabilitiesFail_FallsBackToSafeProbingRules()
    {
        var backend = new FakeDdcBackend();
        var handle = new IntPtr(401);
        backend.AddMonitor("mon-1", "Generic Monitor", @"\\.\DISPLAY1", isPrimary: true, handle: handle, capabilities: null);
        backend.SetVcpState(handle, 0x10, current: 60, max: 100, isContinuous: true);
        backend.SetVcpState(handle, 0x8D, current: 0x02, max: 0x02, isContinuous: false);
        backend.SetVcpState(handle, 0xD6, current: 0x01, max: 0x05, isContinuous: false);
        backend.SetVcpState(handle, 0x60, current: 0x11, max: 0x1B, isContinuous: false);
        backend.SetVcpState(handle, 0x14, current: 0x05, max: 0x0D, isContinuous: false);

        await using var service = new DdcMonitorService(backend, TimeSpan.Zero);
        var monitors = await service.GetMonitorsAsync();

        var loaded = await service.LoadMonitorFeaturesAsync(monitors[0].Id);

        Assert.True(loaded.Monitor.SupportsDdcCi);
        Assert.True(loaded.Monitor.IsFallbackMode);

        var brightness = Assert.Single(loaded.Features, f => f.Code == 0x10);
        Assert.Equal(VcpControlKind.Continuous, brightness.ControlKind);
        Assert.False(brightness.IsFallbackUnverified);

        var mute = Assert.Single(loaded.Features, f => f.Code == 0x8D);
        Assert.Equal(VcpControlKind.NonContinuous, mute.ControlKind);
        Assert.NotEmpty(mute.Options);

        var power = Assert.Single(loaded.Features, f => f.Code == 0xD6);
        Assert.Equal(VcpControlKind.NonContinuous, power.ControlKind);
        Assert.NotEmpty(power.Options);

        var input = Assert.Single(loaded.Features, f => f.Code == 0x60);
        Assert.Equal(VcpControlKind.FallbackNumeric, input.ControlKind);
        Assert.True(input.IsFallbackUnverified);
        Assert.True(input.RequiresConfirmation);
        Assert.Empty(input.Options);

        var color = Assert.Single(loaded.Features, f => f.Code == 0x14);
        Assert.Equal(VcpControlKind.FallbackNumeric, color.ControlKind);
        Assert.True(color.IsFallbackUnverified);
        Assert.Empty(color.Options);
    }

    [Fact]
    public async Task LoadMonitorFeaturesAsync_WhenDdcCompletelyUnsupported_ReturnsSupportsDdcCiFalseWithGuidanceMessage()
    {
        var backend = new FakeDdcBackend();
        backend.AddMonitor("mon-1", "Internal Laptop Panel", @"\\.\DISPLAY1", isPrimary: true, handle: new IntPtr(501), capabilities: null);

        await using var service = new DdcMonitorService(backend, TimeSpan.Zero);
        var monitors = await service.GetMonitorsAsync();

        var loaded = await service.LoadMonitorFeaturesAsync(monitors[0].Id);

        Assert.False(loaded.Monitor.SupportsDdcCi);
        Assert.Empty(loaded.Features);
        Assert.Contains("DDC/CI", loaded.Monitor.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task SaveCurrentSettingsAsync_OnlyCallsBackendWhenExplicitlyInvoked()
    {
        var backend = new FakeDdcBackend();
        var handle = new IntPtr(601);
        backend.AddMonitor("mon-1", "ASUS ProArt", @"\\.\DISPLAY1", isPrimary: true, handle: handle, capabilities: "(vcp(10))");
        backend.SetVcpState(handle, 0x10, current: 50, max: 100, isContinuous: true);

        await using var service = new DdcMonitorService(backend, TimeSpan.Zero);
        var monitors = await service.GetMonitorsAsync();

        var writeOk = await service.SetVcpAsync(monitors[0].Id, 0x10, 80);
        Assert.True(writeOk);
        Assert.Equal(0, backend.SaveCalls);

        var saveOk = await service.SaveCurrentSettingsAsync(monitors[0].Id);
        Assert.True(saveOk);
        Assert.Equal(1, backend.SaveCalls);
    }

    [Theory]
    [InlineData("(prot(monitor)vcp(10 60(")]
    [InlineData("(vcp(10 14 60 DF))")]
    public async Task LoadMonitorFeaturesAsync_DiscreteCodesWithoutAdvertisedValues_StayFallbackNumericWithConfirmation(string capabilities)
    {
        var backend = new FakeDdcBackend();
        var handle = new IntPtr(701);
        backend.AddMonitor("mon-1", "Quirky Monitor", @"\\.\DISPLAY1", isPrimary: true, handle: handle, capabilities: capabilities);
        backend.SetVcpState(handle, 0x10, current: 50, max: 100, isContinuous: true);
        backend.SetVcpState(handle, 0x14, current: 0x05, max: 0x0D, isContinuous: true);
        backend.SetVcpState(handle, 0x60, current: 0x11, max: 0x1B, isContinuous: true);
        backend.SetVcpState(handle, 0xDF, current: 0x0202, max: 0xFFFF, isContinuous: true);

        await using var service = new DdcMonitorService(backend, TimeSpan.Zero);
        var monitors = await service.GetMonitorsAsync();

        var loaded = await service.LoadMonitorFeaturesAsync(monitors[0].Id);

        var brightness = Assert.Single(loaded.Features, f => f.Code == 0x10);
        Assert.Equal(VcpControlKind.Continuous, brightness.ControlKind);

        var input = Assert.Single(loaded.Features, f => f.Code == 0x60);
        Assert.Equal(VcpControlKind.FallbackNumeric, input.ControlKind);
        Assert.True(input.RequiresConfirmation);

        foreach (var nonContinuous in loaded.Features.Where(f => f.Code is 0x14 or 0xDF))
        {
            Assert.Equal(VcpControlKind.FallbackNumeric, nonContinuous.ControlKind);
        }
    }

    [Fact]
    public async Task LoadMonitorFeaturesAsync_LenovoR27qeProfile_AppliesOsdColorNamesAndCleansGammaHeaderBytes()
    {
        var backend = new FakeDdcBackend();
        var handle = new IntPtr(801);
        backend.AddMonitor(
            "mon-1",
            "R27qe",
            @"\\.\DISPLAY1",
            isPrimary: true,
            handle: handle,
            capabilities: "(prot(monitor)model(Lenovo Legion R27qe)vcp(14(01 05 06 08 0B 0F) 72(05 78 FB 00 50 64 78 8C A0)))");
        // High-byte polluted current value (0x0106) should still match 0x06 -> "Neutral"
        backend.SetVcpState(handle, 0x14, current: 0x0106, max: 0x0F, isContinuous: true);
        backend.SetVcpState(handle, 0x72, current: 0x00, max: 0xA0, isContinuous: true);

        await using var service = new DdcMonitorService(backend, TimeSpan.Zero);
        var monitors = await service.GetMonitorsAsync();

        var loaded = await service.LoadMonitorFeaturesAsync(monitors[0].Id);

        var color = Assert.Single(loaded.Features, f => f.Code == 0x14);
        Assert.Equal((ushort)0x06, color.CurrentValue);
        Assert.Equal(
            ["sRGB", "Warm", "Neutral", "Cool", "User", "DCI-P3"],
            color.Options.Select(o => o.Label).ToArray());

        var gamma = Assert.Single(loaded.Features, f => f.Code == 0x72);
        Assert.Equal(
            ["Default", "Gamma 1.8", "Gamma 2.0", "Gamma 2.2", "Gamma 2.4", "Gamma 2.6"],
            gamma.Options.Select(o => o.Label).ToArray());
    }

    private sealed class FakeDdcBackend : IDdcBackend
    {
        private readonly List<FakeMonitorEntry> _entries = [];
        private readonly Dictionary<(IntPtr Handle, byte Code), VcpReadResult> _vcpValues = new();

        public List<IntPtr> DestroyedHandles { get; } = [];
        public int SaveCalls { get; private set; }

        public void AddMonitor(string id, string friendlyName, string deviceName, bool isPrimary, IntPtr handle, string? capabilities = null)
        {
            _entries.Add(new FakeMonitorEntry(id, friendlyName, friendlyName, deviceName, isPrimary, handle, capabilities));
        }

        public void ClearAndReplaceHandle(string id, IntPtr newHandle)
        {
            var idx = _entries.FindIndex(e => e.Id == id);
            if (idx >= 0)
            {
                _entries[idx] = _entries[idx] with { Handle = newHandle };
            }
        }

        public void SetVcpState(IntPtr handle, byte code, ushort current, ushort max, bool isContinuous)
        {
            _vcpValues[(handle, code)] = new VcpReadResult(true, current, max, isContinuous);
        }

        public IReadOnlyList<EnumeratedPhysicalMonitor> EnumerateMonitors() =>
            _entries.Select(e => new EnumeratedPhysicalMonitor(e.Id, e.FriendlyName, e.RawDescription, e.DeviceName, e.IsPrimary, e.Handle)).ToList();

        public void DestroyMonitorHandle(IntPtr handle) => DestroyedHandles.Add(handle);

        public bool TryGetCapabilitiesString(IntPtr handle, out string capabilities)
        {
            var entry = _entries.FirstOrDefault(e => e.Handle == handle);
            if (entry?.Capabilities is { Length: > 0 } caps)
            {
                capabilities = caps;
                return true;
            }

            capabilities = string.Empty;
            return false;
        }

        public VcpReadResult GetVcpFeature(IntPtr handle, byte vcpCode)
        {
            if (_vcpValues.TryGetValue((handle, vcpCode), out var value))
            {
                return value;
            }

            return new VcpReadResult(false, 0, 0, false, "VCP read failed.");
        }

        public bool SetVcpFeature(IntPtr handle, byte vcpCode, ushort newValue)
        {
            if (_vcpValues.TryGetValue((handle, vcpCode), out var existing))
            {
                _vcpValues[(handle, vcpCode)] = existing with { CurrentValue = newValue };
                return true;
            }

            return false;
        }

        public bool SaveCurrentSettings(IntPtr handle)
        {
            SaveCalls++;
            return true;
        }

        private sealed record FakeMonitorEntry(
            string Id,
            string FriendlyName,
            string RawDescription,
            string DeviceName,
            bool IsPrimary,
            IntPtr Handle,
            string? Capabilities);
    }
}
