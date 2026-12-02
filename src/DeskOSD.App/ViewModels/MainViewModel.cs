using System.Collections.ObjectModel;
using DeskOSD.App.Helpers;
using DeskOSD.App.Services;
using DeskOSD.Core.Models;
using DeskOSD.Core.Services;

namespace DeskOSD.App.ViewModels;

public sealed class MainViewModel : ObservableObject, IDisposable
{
    private readonly IMonitorService _monitorService;
    private readonly ISettingsStore _settingsStore;
    private readonly ITrayService _trayService;
    private readonly IDialogService _dialogService;

    private MonitorInfo? _selectedMonitor;
    private bool _isLoading;
    private bool _hasInitialized;
    private bool _isSettingsOpen;
    private bool _keepInSystemTray;
    private bool _suppressSettingsSave;
    private bool _suppressMonitorLoad;
    private string _statusMessage = "Ready";
    private string _ddcWarningMessage = string.Empty;
    private bool _showDdcWarning;
    private CancellationTokenSource? _loadCts;
    private CancellationTokenSource? _refreshCts;
    private CancellationTokenSource? _displayChangeCts;

    public ObservableCollection<MonitorInfo> Monitors { get; } = [];
    public ObservableCollection<VcpFeatureViewModel> DisplayFeatures { get; } = [];
    public ObservableCollection<VcpFeatureViewModel> ColorFeatures { get; } = [];
    public ObservableCollection<VcpFeatureViewModel> InputAudioFeatures { get; } = [];

    public RawVcpViewModel RawVcp { get; }
    public AsyncRelayCommand RefreshCommand { get; }
    public RelayCommand ToggleSettingsCommand { get; }

    public MainViewModel(
        IMonitorService monitorService,
        ISettingsStore settingsStore,
        ITrayService trayService,
        IDialogService dialogService)
    {
        _monitorService = monitorService;
        _settingsStore = settingsStore;
        _trayService = trayService;
        _dialogService = dialogService;

        RawVcp = new RawVcpViewModel(_monitorService, _dialogService, SetStatus);
        RefreshCommand = new AsyncRelayCommand(RefreshMonitorsAsync);
        ToggleSettingsCommand = new RelayCommand(() => IsSettingsOpen = !IsSettingsOpen);

        LoadInitialSettings();
    }

    public MonitorInfo? SelectedMonitor
    {
        get => _selectedMonitor;
        set
        {
            if (!SetProperty(ref _selectedMonitor, value))
            {
                return;
            }

            OnPropertyChanged(nameof(SingleMonitorTitle));

            if (!_suppressMonitorLoad && value is not null)
            {
                _ = LoadSelectedMonitorAsync(value);
            }
        }
    }

    public bool HasMultipleMonitors => Monitors.Count > 1;

    public string SingleMonitorTitle => SelectedMonitor?.FriendlyName ?? "No monitors detected";

    public bool HasDisplayTab => DisplayFeatures.Count > 0;
    public bool HasColorTab => ColorFeatures.Count > 0;
    public bool HasInputAudioTab => InputAudioFeatures.Count > 0;

    public bool IsLoading
    {
        get => _isLoading;
        private set
        {
            if (SetProperty(ref _isLoading, value))
            {
                OnPropertyChanged(nameof(IsContentReady));
            }
        }
    }

    public bool IsContentReady => _hasInitialized && !_isLoading;

    public bool IsSettingsOpen
    {
        get => _isSettingsOpen;
        set => SetProperty(ref _isSettingsOpen, value);
    }

    public bool KeepInSystemTray
    {
        get => _keepInSystemTray;
        set
        {
            if (!SetProperty(ref _keepInSystemTray, value))
            {
                return;
            }

            _trayService.IsVisible = value;
            if (!_suppressSettingsSave)
            {
                _settingsStore.Save(new AppSettings(KeepInSystemTray: value));
                SetStatus(value
                    ? "System tray mode enabled."
                    : "System tray mode disabled.");
            }
        }
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public string DdcWarningMessage
    {
        get => _ddcWarningMessage;
        private set => SetProperty(ref _ddcWarningMessage, value);
    }

    public bool ShowDdcWarning
    {
        get => _showDdcWarning;
        private set => SetProperty(ref _showDdcWarning, value);
    }

    public Task InitializeAsync() => RefreshMonitorsAsync();

    public void OnDisplaySettingsChanged()
    {
        _displayChangeCts?.Cancel();
        _displayChangeCts?.Dispose();
        var cts = new CancellationTokenSource();
        _displayChangeCts = cts;

        _ = DebouncedDisplayChangeRefreshAsync(cts.Token);
    }

    private async Task DebouncedDisplayChangeRefreshAsync(CancellationToken token)
    {
        try
        {
            await Task.Delay(400, token);
            await RefreshMonitorsAsync();
        }
        catch (OperationCanceledException)
        {
            // Superseded by another topology notification
        }
    }

    public async Task RefreshMonitorsAsync()
    {
        CancelActiveLoad();
        CancelActiveRefresh();
        var refreshCts = new CancellationTokenSource();
        _refreshCts = refreshCts;

        IsLoading = true;
        SetStatus("Scanning connected monitors...");

        try
        {
            var previousId = SelectedMonitor?.Id;
            var list = await _monitorService.GetMonitorsAsync(refreshCts.Token);
            if (refreshCts.Token.IsCancellationRequested || _refreshCts != refreshCts)
            {
                return;
            }

            Monitors.Clear();
            foreach (var m in list)
            {
                Monitors.Add(m);
            }

            OnPropertyChanged(nameof(HasMultipleMonitors));

            var next = list.FirstOrDefault(m => m.Id == previousId)
                       ?? list.FirstOrDefault(m => m.IsPrimary)
                       ?? list.FirstOrDefault();

            _suppressMonitorLoad = true;
            try
            {
                SelectedMonitor = next;
            }
            finally
            {
                _suppressMonitorLoad = false;
            }

            if (next is not null)
            {
                await LoadSelectedMonitorAsync(next);
            }
            else
            {
                ClearFeatures();
                RawVcp.UpdateMonitor(null);
                ShowDdcWarning = true;
                DdcWarningMessage = "No physical monitors were detected. Click Refresh to scan again.";
                SetStatus("No monitors detected.");
            }
        }
        catch (OperationCanceledException)
        {
            // Superseded by a newer refresh request
        }
        catch (Exception ex)
        {
            if (_refreshCts == refreshCts)
            {
                ShowDdcWarning = true;
                DdcWarningMessage = $"Failed to enumerate monitors: {ex.Message}";
                SetStatus("Monitor scan failed.");
            }
        }
        finally
        {
            if (_refreshCts == refreshCts)
            {
                _refreshCts = null;
                refreshCts.Dispose();
                _hasInitialized = true;
                IsLoading = false;
                OnPropertyChanged(nameof(IsContentReady));
            }
        }
    }

    private async Task LoadSelectedMonitorAsync(MonitorInfo monitor)
    {
        CancelActiveLoad();
        var cts = new CancellationTokenSource();
        _loadCts = cts;

        IsLoading = true;
        ShowDdcWarning = false;
        DdcWarningMessage = string.Empty;
        SetStatus($"Reading DDC/CI capabilities from {monitor.FriendlyName}...");

        try
        {
            var result = await _monitorService.LoadMonitorFeaturesAsync(monitor.Id, cts.Token);
            if (cts.Token.IsCancellationRequested)
            {
                return;
            }

            ClearFeatures();
            var adjustableCount = 0;
            foreach (var feature in result.Features)
            {
                if (feature.IsProtocolInternal || feature.IsVendorSpecific)
                {
                    continue;
                }

                var vm = new VcpFeatureViewModel(
                    result.Monitor.Id,
                    feature,
                    _monitorService,
                    _dialogService,
                    SetStatus);

                switch (feature.Category)
                {
                    case VcpCategory.Display:
                        DisplayFeatures.Add(vm);
                        adjustableCount++;
                        break;
                    case VcpCategory.Color:
                        ColorFeatures.Add(vm);
                        if (feature.Code == 0x14)
                        {
                            vm.ValueConfirmed += OnColorTemperatureConfirmed;
                        }
                        adjustableCount++;
                        break;
                    case VcpCategory.InputAudio:
                        InputAudioFeatures.Add(vm);
                        adjustableCount++;
                        break;
                    default:
                        vm.Dispose();
                        break;
                }
            }

            UpdateColorGainDependencies();
            NotifyTabVisibility();
            RawVcp.UpdateMonitor(result.Monitor, result.Features);

            if (!result.Monitor.SupportsDdcCi)
            {
                ShowDdcWarning = true;
                DdcWarningMessage = result.Monitor.ErrorMessage
                    ?? "Monitor did not respond to DDC/CI. Enable DDC/CI in your monitor's on-screen menu and click Retry.";
                SetStatus($"{result.Monitor.FriendlyName} did not respond to DDC/CI.");
            }
            else if (result.Monitor.IsFallbackMode)
            {
                SetStatus($"Loaded {adjustableCount} controls (basic compatibility mode).");
            }
            else
            {
                SetStatus($"Loaded {adjustableCount} hardware controls from {result.Monitor.FriendlyName}.");
            }
        }
        catch (OperationCanceledException)
        {
            // Superseded by monitor switch or refresh
        }
        catch (Exception ex)
        {
            ClearFeatures();
            RawVcp.UpdateMonitor(monitor);
            ShowDdcWarning = true;
            DdcWarningMessage = $"Error communicating with {monitor.FriendlyName}: {ex.Message}";
            SetStatus("DDC/CI read error.");
        }
        finally
        {
            if (_loadCts == cts && _refreshCts is null)
            {
                _hasInitialized = true;
                IsLoading = false;
                OnPropertyChanged(nameof(IsContentReady));
            }
        }
    }

    private void LoadInitialSettings()
    {
        var settings = _settingsStore.Load();
        _suppressSettingsSave = true;
        try
        {
            KeepInSystemTray = settings.KeepInSystemTray;
            _trayService.IsVisible = settings.KeepInSystemTray;
        }
        finally
        {
            _suppressSettingsSave = false;
        }
    }

    private static void DisposeCollection(ObservableCollection<VcpFeatureViewModel> items)
    {
        foreach (var item in items)
        {
            item.Dispose();
        }

        items.Clear();
    }

    private void ClearFeatures()
    {
        foreach (var colorFeature in ColorFeatures)
        {
            if (colorFeature.Code == 0x14)
            {
                colorFeature.ValueConfirmed -= OnColorTemperatureConfirmed;
            }
        }

        DisposeCollection(DisplayFeatures);
        DisposeCollection(ColorFeatures);
        DisposeCollection(InputAudioFeatures);
        NotifyTabVisibility();
    }

    private void OnColorTemperatureConfirmed(object? sender, ushort newPresetValue)
    {
        UpdateColorGainDependencies();
        _ = RefreshRgbGainValuesAsync();
    }

    private void UpdateColorGainDependencies()
    {
        var colorTemp = ColorFeatures.FirstOrDefault(f => f.Code == 0x14);
        if (colorTemp is null)
        {
            return;
        }

        var hasUserPreset = colorTemp.Options.Any(o => o.Value is 0x0B or 0x0C or 0x0D);
        if (!hasUserPreset)
        {
            return;
        }

        var isUserSelected = colorTemp.CurrentValue is 0x0B or 0x0C or 0x0D;
        var userLabel = colorTemp.Options.FirstOrDefault(o => o.Value == 0x0B)?.Label
                        ?? colorTemp.Options.FirstOrDefault(o => o.Value is 0x0C or 0x0D)?.Label
                        ?? "User";
        var hint = $"Select {userLabel} in Color Temperature to adjust RGB Gain.";
        var hintAssigned = false;

        foreach (var feature in ColorFeatures)
        {
            if (feature.Code is 0x16 or 0x18 or 0x1A or 0x6C or 0x6E or 0x70)
            {
                var featureHint = !isUserSelected && !hintAssigned ? hint : null;
                if (featureHint is not null)
                {
                    hintAssigned = true;
                }

                feature.SetDependencyState(isUserSelected, featureHint);
            }
        }
    }

    private async Task RefreshRgbGainValuesAsync()
    {
        var monitorId = SelectedMonitor?.Id;
        if (string.IsNullOrWhiteSpace(monitorId))
        {
            return;
        }

        var rgbFeatures = ColorFeatures
            .Where(f => f.Code is 0x16 or 0x18 or 0x1A or 0x6C or 0x6E or 0x70)
            .ToList();

        foreach (var feature in rgbFeatures)
        {
            try
            {
                var read = await _monitorService.ReadRawVcpAsync(monitorId, feature.Code);
                if (read.Success)
                {
                    feature.UpdateFromHardware(read.CurrentValue);
                }
            }
            catch
            {
                // Ignore transient read errors during RGB refresh
            }
        }
    }

    private void NotifyTabVisibility()
    {
        OnPropertyChanged(nameof(HasDisplayTab));
        OnPropertyChanged(nameof(HasColorTab));
        OnPropertyChanged(nameof(HasInputAudioTab));
    }

    private void SetStatus(string message) => StatusMessage = message;

    private void CancelActiveLoad()
    {
        if (_loadCts is not null)
        {
            _loadCts.Cancel();
            _loadCts.Dispose();
            _loadCts = null;
        }
    }

    private void CancelActiveRefresh()
    {
        if (_refreshCts is not null)
        {
            _refreshCts.Cancel();
            _refreshCts.Dispose();
            _refreshCts = null;
        }
    }

    public void Dispose()
    {
        CancelActiveLoad();
        CancelActiveRefresh();
        _displayChangeCts?.Cancel();
        _displayChangeCts?.Dispose();
        _displayChangeCts = null;
        ClearFeatures();
    }
}
