using DeskOSD.App.Helpers;
using DeskOSD.App.Services;
using DeskOSD.Core.Mccs;
using DeskOSD.Core.Models;
using DeskOSD.Core.Services;

namespace DeskOSD.App.ViewModels;

public sealed class RawVcpViewModel : ObservableObject
{
    private readonly IMonitorService _monitorService;
    private readonly IDialogService _dialogService;
    private readonly Action<string> _reportStatus;

    private string? _monitorId;
    private string _codeInput = "0x10";
    private string _valueInput = string.Empty;
    private string _lastReadSummary = "Enter a hex VCP code (e.g. 10 or 0x10) and click Read.";
    private string _rawCapabilities = "No capabilities string reported.";
    private string _modelSummary = "Unknown";
    private string _mccsVersionSummary = "Unknown";
    private string _ddcStatusSummary = "Not loaded";
    private string _panelTypeSummary = string.Empty;
    private string _usageTimeSummary = string.Empty;
    private string _firmwareSummary = string.Empty;
    private bool _isBusy;

    public AsyncRelayCommand ReadCommand { get; }
    public AsyncRelayCommand WriteCommand { get; }
    public AsyncRelayCommand SaveToMonitorCommand { get; }

    public RawVcpViewModel(
        IMonitorService monitorService,
        IDialogService dialogService,
        Action<string> reportStatus)
    {
        _monitorService = monitorService;
        _dialogService = dialogService;
        _reportStatus = reportStatus;

        ReadCommand = new AsyncRelayCommand(ReadAsync, () => !IsBusy && !string.IsNullOrWhiteSpace(_monitorId));
        WriteCommand = new AsyncRelayCommand(WriteAsync, () => !IsBusy && !string.IsNullOrWhiteSpace(_monitorId));
        SaveToMonitorCommand = new AsyncRelayCommand(SaveToMonitorAsync, () => !IsBusy && !string.IsNullOrWhiteSpace(_monitorId));
    }

    public string CodeInput
    {
        get => _codeInput;
        set => SetProperty(ref _codeInput, value);
    }

    public string ValueInput
    {
        get => _valueInput;
        set => SetProperty(ref _valueInput, value);
    }

    public string LastReadSummary
    {
        get => _lastReadSummary;
        private set => SetProperty(ref _lastReadSummary, value);
    }

    public string RawCapabilities
    {
        get => _rawCapabilities;
        private set => SetProperty(ref _rawCapabilities, value);
    }

    public string ModelSummary
    {
        get => _modelSummary;
        private set => SetProperty(ref _modelSummary, value);
    }

    public string MccsVersionSummary
    {
        get => _mccsVersionSummary;
        private set => SetProperty(ref _mccsVersionSummary, value);
    }

    public string DdcStatusSummary
    {
        get => _ddcStatusSummary;
        private set => SetProperty(ref _ddcStatusSummary, value);
    }

    public string PanelTypeSummary
    {
        get => _panelTypeSummary;
        private set
        {
            if (SetProperty(ref _panelTypeSummary, value))
            {
                OnPropertyChanged(nameof(HasPanelType));
            }
        }
    }

    public bool HasPanelType => !string.IsNullOrWhiteSpace(_panelTypeSummary);

    public string UsageTimeSummary
    {
        get => _usageTimeSummary;
        private set
        {
            if (SetProperty(ref _usageTimeSummary, value))
            {
                OnPropertyChanged(nameof(HasUsageTime));
            }
        }
    }

    public bool HasUsageTime => !string.IsNullOrWhiteSpace(_usageTimeSummary);

    public string FirmwareSummary
    {
        get => _firmwareSummary;
        private set
        {
            if (SetProperty(ref _firmwareSummary, value))
            {
                OnPropertyChanged(nameof(HasFirmware));
            }
        }
    }

    public bool HasFirmware => !string.IsNullOrWhiteSpace(_firmwareSummary);

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                RaiseCommands();
            }
        }
    }

    public void UpdateMonitor(MonitorInfo? monitor, IReadOnlyList<VcpFeatureState>? features = null)
    {
        _monitorId = monitor?.Id;
        if (monitor is null)
        {
            ModelSummary = "None";
            MccsVersionSummary = "N/A";
            DdcStatusSummary = "No monitor selected";
            RawCapabilities = "No capabilities string reported.";
            PanelTypeSummary = string.Empty;
            UsageTimeSummary = string.Empty;
            FirmwareSummary = string.Empty;
        }
        else
        {
            ModelSummary = !string.IsNullOrWhiteSpace(monitor.ModelName) ? monitor.ModelName : monitor.FriendlyName;
            MccsVersionSummary = !string.IsNullOrWhiteSpace(monitor.MccsVersion) ? monitor.MccsVersion : "Unavailable";
            DdcStatusSummary = monitor.SupportsDdcCi
                ? (monitor.IsFallbackMode ? "Connected (Basic DDC/CI Mode)" : "Connected (DDC/CI)")
                : "Not responding to DDC/CI";
            RawCapabilities = !string.IsNullOrWhiteSpace(monitor.CapabilitiesRaw)
                ? monitor.CapabilitiesRaw
                : "No capabilities string reported by monitor.";

            var panel = features?.FirstOrDefault(f => f.Code == 0xB6 && f.IsReadable);
            PanelTypeSummary = panel is not null
                ? MccsCatalog.FormatOptionLabel(0xB6, panel.CurrentValue)
                : string.Empty;

            var usage = features?.FirstOrDefault(f => f.Code == 0xC0 && f.IsReadable);
            UsageTimeSummary = usage is not null
                ? $"{usage.CurrentValue:N0} hours"
                : string.Empty;

            var firmware = features?.FirstOrDefault(f => f.Code == 0xC9 && f.IsReadable);
            if (firmware is not null && firmware.CurrentValue > 0)
            {
                var major = firmware.CurrentValue >> 8;
                var minor = firmware.CurrentValue & 0xFF;
                FirmwareSummary = major > 0 ? $"{major}.{minor}" : firmware.CurrentValue.ToString();
            }
            else
            {
                FirmwareSummary = string.Empty;
            }
        }

        RaiseCommands();
    }

    private async Task ReadAsync()
    {
        if (string.IsNullOrWhiteSpace(_monitorId))
        {
            return;
        }

        if (!HexParser.TryParseByte(CodeInput, out var code))
        {
            LastReadSummary = "Invalid VCP code. Enter 1-2 hex digits (e.g. 10 or 0x10).";
            return;
        }

        IsBusy = true;
        try
        {
            var result = await _monitorService.ReadRawVcpAsync(_monitorId, code);
            if (result.Success)
            {
                var def = MccsCatalog.GetDefinition(code);
                var kind = result.IsContinuous ? "Continuous" : "Discrete";
                LastReadSummary = $"0x{code:X2} ({def.Name}): Current = {result.CurrentValue} (0x{result.CurrentValue:X2}), Max = {result.MaxValue} (0x{result.MaxValue:X2}) [{kind}]";
                ValueInput = result.CurrentValue.ToString();
                _reportStatus($"Read VCP 0x{code:X2}: {result.CurrentValue}.");
            }
            else
            {
                LastReadSummary = $"Read 0x{code:X2} failed: {result.ErrorMessage ?? "No response from monitor."}";
                _reportStatus($"Failed to read VCP 0x{code:X2}.");
            }
        }
        catch (Exception ex)
        {
            LastReadSummary = $"Read 0x{code:X2} error: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task WriteAsync()
    {
        if (string.IsNullOrWhiteSpace(_monitorId))
        {
            return;
        }

        if (!HexParser.TryParseByte(CodeInput, out var code))
        {
            LastReadSummary = "Invalid VCP code. Enter 1-2 hex digits (e.g. 10 or 0x10).";
            return;
        }

        if (!HexParser.TryParseUShort(ValueInput, out var value))
        {
            LastReadSummary = "Invalid value. Enter decimal (e.g. 75) or hex (e.g. 0x4B).";
            return;
        }

        if (MccsCatalog.RequiresConfirmationForValue(code, value))
        {
            var message = MccsCatalog.GetConfirmationMessage(code, value);
            if (!_dialogService.Confirm($"Confirm VCP 0x{code:X2}", message))
            {
                return;
            }
        }

        IsBusy = true;
        try
        {
            var ok = await _monitorService.SetVcpAsync(_monitorId, code, value, coalesce: false);
            LastReadSummary = ok
                ? $"Wrote 0x{code:X2} = {value} (0x{value:X2})."
                : $"Monitor rejected write to 0x{code:X2}.";
            _reportStatus(LastReadSummary);
        }
        catch (Exception ex)
        {
            LastReadSummary = $"Write 0x{code:X2} error: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task SaveToMonitorAsync()
    {
        if (string.IsNullOrWhiteSpace(_monitorId))
        {
            return;
        }

        IsBusy = true;
        try
        {
            var ok = await _monitorService.SaveCurrentSettingsAsync(_monitorId);
            _reportStatus(ok
                ? "Saved current settings to monitor memory."
                : "Monitor did not acknowledge SaveCurrentSettings.");
        }
        catch (Exception ex)
        {
            _reportStatus($"Failed to save settings to monitor: {ex.Message}");
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void RaiseCommands()
    {
        ReadCommand.RaiseCanExecuteChanged();
        WriteCommand.RaiseCanExecuteChanged();
        SaveToMonitorCommand.RaiseCanExecuteChanged();
    }
}
