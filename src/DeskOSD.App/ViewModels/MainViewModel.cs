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
    public ObservableCollection<VcpFeatureViewModel> AdvancedFeatures { get; } = [];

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
    public bool HasAdvancedFeatures => AdvancedFeatures.Count > 0;
    public string AdvancedFeaturesHeader => $"Manufacturer-Specific Controls ({AdvancedFeatures.Count})";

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
                if (feature.IsProtocolInternal)
                {
                    continue;
                }

                adjustableCount++;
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
                        break;
                    case VcpCategory.Color:
                        ColorFeatures.Add(vm);
                        break;
                    case VcpCategory.InputAudio:
                        InputAudioFeatures.Add(vm);
                        break;
                    default:
                        AdvancedFeatures.Add(vm);
                        break;
                }
            }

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

    private void ClearFeatures()
    {
        DisposeCollection(DisplayFeatures);
        DisposeCollection(ColorFeatures);
        DisposeCollection(InputAudioFeatures);
        DisposeCollection(AdvancedFeatures);
        NotifyTabVisibility();
    }

    private static void DisposeCollection(ObservableCollection<VcpFeatureViewModel> items)
    {
        foreach (var item in items)
        {
            item.Dispose();
        }

        items.Clear();
    }

    private void NotifyTabVisibility()
    {
        OnPropertyChanged(nameof(HasDisplayTab));
        OnPropertyChanged(nameof(HasColorTab));
        OnPropertyChanged(nameof(HasInputAudioTab));
        OnPropertyChanged(nameof(HasAdvancedFeatures));
        OnPropertyChanged(nameof(AdvancedFeaturesHeader));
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
