using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using DeskOSD.App.Services;
using DeskOSD.App.ViewModels;

namespace DeskOSD.App.Views;

public partial class MainWindow : Window
{
    private const int DWMWA_SYSTEMBACKDROP_TYPE = 38;
    private const int DWMSBT_NONE = 1;

    private const double CompactLoadingHeight = 145;
    private const double CompactMinHeight = 135;
    private const double ExpandedMinHeight = 420;
    private const double DefaultExpandedHeight = 540;

    private readonly MainViewModel _viewModel;
    private double _expandedHeight = DefaultExpandedHeight;
    private bool _isCompact = true;
    private bool _isExplicitExit;

    [StructLayout(LayoutKind.Sequential)]
    private struct MARGINS
    {
        public int Left;
        public int Right;
        public int Top;
        public int Bottom;
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    [DllImport("dwmapi.dll")]
    private static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref MARGINS pMarInset);

    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = _viewModel;

        Icon = AppIconFactory.CreateWindowIconSource();

        Loaded += OnLoaded;
        Closing += OnClosing;
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        EnableOpaqueClearTypeSurface();
    }

    private void EnableOpaqueClearTypeSurface()
    {
        // .NET 9 WPF Fluent ThemeMode enables a transparent Mica DWM backdrop which forces
        // WPF to disable RGB ClearType subpixel rendering. Switching the client area back to
        // an opaque surface restores full native Windows RGB ClearType while preserving the
        // Fluent dark/light titlebar and control styles.
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero)
        {
            return;
        }

        var backdrop = DWMSBT_NONE;
        _ = DwmSetWindowAttribute(hwnd, DWMWA_SYSTEMBACKDROP_TYPE, ref backdrop, sizeof(int));

        var margins = new MARGINS();
        _ = DwmExtendFrameIntoClientArea(hwnd, ref margins);

        if (HwndSource.FromHwnd(hwnd)?.CompositionTarget is { } target)
        {
            var bgColor = Background is SolidColorBrush brush
                ? System.Windows.Media.Color.FromRgb(brush.Color.R, brush.Color.G, brush.Color.B)
                : System.Windows.Media.Color.FromRgb(0x20, 0x20, 0x20);
            target.BackgroundColor = bgColor;
        }
    }

    public void ForceExit()
    {
        _isExplicitExit = true;
        Close();
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        EnableOpaqueClearTypeSurface();
        await _viewModel.InitializeAsync();
        SyncWindowSizeForContent();
        EnsureVisibleTabSelected();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainViewModel.IsContentReady)
            or nameof(MainViewModel.HasDisplayTab)
            or nameof(MainViewModel.HasColorTab)
            or nameof(MainViewModel.HasInputAudioTab))
        {
            Dispatcher.BeginInvoke(() =>
            {
                SyncWindowSizeForContent();
                if (_viewModel.IsContentReady)
                {
                    EnsureVisibleTabSelected();
                }
            });
        }
    }

    private void SyncWindowSizeForContent()
    {
        if (WindowState != WindowState.Normal)
        {
            return;
        }

        if (_viewModel.IsContentReady)
        {
            if (_isCompact)
            {
                _isCompact = false;
                MinHeight = ExpandedMinHeight;
                Height = Math.Max(_expandedHeight, ExpandedMinHeight);

                var workArea = SystemParameters.WorkArea;
                if (Top + Height > workArea.Bottom)
                {
                    Top = Math.Max(workArea.Top, workArea.Bottom - Height);
                }
            }
        }
        else if (!_isCompact)
        {
            if (ActualHeight >= ExpandedMinHeight)
            {
                _expandedHeight = ActualHeight;
            }

            _isCompact = true;
            MinHeight = CompactMinHeight;
            Height = CompactLoadingHeight;
        }
    }

    private void EnsureVisibleTabSelected()
    {
        if (CategoryTabs.SelectedItem is TabItem current && current.Visibility == Visibility.Visible)
        {
            return;
        }

        foreach (var item in CategoryTabs.Items)
        {
            if (item is TabItem tab && tab.Visibility == Visibility.Visible)
            {
                CategoryTabs.SelectedItem = tab;
                return;
            }
        }
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (!_isExplicitExit && _viewModel.KeepInSystemTray)
        {
            e.Cancel = true;
            Hide();
            return;
        }

        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        System.Windows.Application.Current.Shutdown();
    }

    private async void Slider_DragCompleted(object sender, DragCompletedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: VcpFeatureViewModel feature })
        {
            await feature.FlushPendingWriteAsync();
        }
    }

    private async void Slider_InteractionCompleted(object sender, InputEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: VcpFeatureViewModel feature })
        {
            await feature.FlushPendingWriteAsync();
        }
    }

    private void CopyCapabilities_Click(object sender, RoutedEventArgs e)
    {
        var text = _viewModel.RawVcp.RawCapabilities;
        if (!string.IsNullOrWhiteSpace(text))
        {
            System.Windows.Clipboard.SetText(text);
        }
    }
}
