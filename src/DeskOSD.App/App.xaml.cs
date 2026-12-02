using System.Windows;
using DeskOSD.App.Services;
using DeskOSD.App.ViewModels;
using DeskOSD.App.Views;
using DeskOSD.Core.Native;
using DeskOSD.Core.Services;
using Microsoft.Win32;

namespace DeskOSD.App;

public partial class App : System.Windows.Application
{
    private SingleInstanceService? _singleInstance;
    private DdcMonitorService? _monitorService;
    private WinFormsTrayService? _trayService;
    private MainViewModel? _mainViewModel;
    private MainWindow? _mainWindow;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _singleInstance = new SingleInstanceService();
        if (!_singleInstance.TryAcquirePrimaryInstance())
        {
            _singleInstance.SignalPrimaryInstance();
            _singleInstance.Dispose();
            _singleInstance = null;
            Shutdown();
            return;
        }

        var backend = new Win32DdcBackend();
        _monitorService = new DdcMonitorService(backend);
        var settingsStore = new JsonSettingsStore();
        _trayService = new WinFormsTrayService();
        var dialogService = new WpfDialogService();

        _mainViewModel = new MainViewModel(_monitorService, settingsStore, _trayService, dialogService);
        _mainWindow = new MainWindow(_mainViewModel);
        MainWindow = _mainWindow;

        _singleInstance.ActivationRequested += OnActivationRequested;
        _trayService.ToggleWindowRequested += OnTrayToggleRequested;
        _trayService.OpenRequested += OnTrayOpenRequested;
        _trayService.ExitRequested += OnTrayExitRequested;
        SystemEvents.DisplaySettingsChanged += OnSystemDisplaySettingsChanged;

        _mainWindow.Show();
    }

    private void OnActivationRequested(object? sender, EventArgs e)
    {
        Dispatcher.BeginInvoke(ShowAndActivateWindow);
    }

    private void OnTrayToggleRequested(object? sender, EventArgs e)
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (_mainWindow is null)
            {
                return;
            }

            if (_mainWindow.IsVisible && _mainWindow.WindowState != WindowState.Minimized)
            {
                _mainWindow.Hide();
            }
            else
            {
                ShowAndActivateWindow();
            }
        });
    }

    private void OnTrayOpenRequested(object? sender, EventArgs e)
    {
        Dispatcher.BeginInvoke(ShowAndActivateWindow);
    }

    private void OnTrayExitRequested(object? sender, EventArgs e)
    {
        Dispatcher.BeginInvoke(() =>
        {
            _mainWindow?.ForceExit();
            Shutdown();
        });
    }

    private void OnSystemDisplaySettingsChanged(object? sender, EventArgs e)
    {
        Dispatcher.BeginInvoke(() => _mainViewModel?.OnDisplaySettingsChanged());
    }

    private void ShowAndActivateWindow()
    {
        if (_mainWindow is null)
        {
            return;
        }

        if (!_mainWindow.IsVisible)
        {
            _mainWindow.Show();
        }

        if (_mainWindow.WindowState == WindowState.Minimized)
        {
            _mainWindow.WindowState = WindowState.Normal;
        }

        _mainWindow.Activate();
        _mainWindow.Topmost = true;
        _mainWindow.Topmost = false;
        _mainWindow.Focus();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        SystemEvents.DisplaySettingsChanged -= OnSystemDisplaySettingsChanged;

        if (_trayService is not null)
        {
            _trayService.ToggleWindowRequested -= OnTrayToggleRequested;
            _trayService.OpenRequested -= OnTrayOpenRequested;
            _trayService.ExitRequested -= OnTrayExitRequested;
            _trayService.Dispose();
            _trayService = null;
        }

        if (_singleInstance is not null)
        {
            _singleInstance.ActivationRequested -= OnActivationRequested;
            _singleInstance.Dispose();
            _singleInstance = null;
        }

        _mainViewModel?.Dispose();
        _mainViewModel = null;

        if (_monitorService is not null)
        {
            _monitorService.DisposeAsync().AsTask().GetAwaiter().GetResult();
            _monitorService = null;
        }

        base.OnExit(e);
    }
}
