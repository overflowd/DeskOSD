using DeskOSD.App.Services;
using DeskOSD.App.ViewModels;
using DeskOSD.Core.Models;
using DeskOSD.Core.Services;
using static DeskOSD.Core.Tests.ViewModels.VcpFeatureViewModelTests;

namespace DeskOSD.Core.Tests.ViewModels;

public sealed class MainViewModelTests
{
    [Fact]
    public async Task InitializeAsync_LoadsMonitorsSettingsAndSyncsTrayVisibility()
    {
        var service = new FakeMonitorService();
        var monitor = new MonitorInfo("mon-1", "DELL U2723QE", "DELL U2723QE", @"\\.\DISPLAY1", true);
        service.Monitors.Add(monitor);
        service.LoadResults["mon-1"] = new MonitorLoadResult(monitor, Array.Empty<VcpFeatureState>());

        var settingsStore = new FakeSettingsStore(new AppSettings(KeepInSystemTray: false));
        var tray = new FakeTrayService();
        var dialog = new FakeDialogService(true);

        var vm = new MainViewModel(service, settingsStore, tray, dialog);
        await vm.InitializeAsync();

        Assert.False(vm.KeepInSystemTray);
        Assert.False(tray.IsVisible);
        Assert.Single(vm.Monitors);
        Assert.Equal("DELL U2723QE", vm.SelectedMonitor?.FriendlyName);
    }

    [Fact]
    public async Task KeepInSystemTray_ToggledOnAndOff_UpdatesTrayImmediatelyAndPersists()
    {
        var service = new FakeMonitorService();
        var settingsStore = new FakeSettingsStore(new AppSettings(KeepInSystemTray: false));
        var tray = new FakeTrayService();
        var dialog = new FakeDialogService(true);

        var vm = new MainViewModel(service, settingsStore, tray, dialog);
        await vm.InitializeAsync();

        vm.KeepInSystemTray = true;
        Assert.True(tray.IsVisible);
        Assert.True(settingsStore.Current.KeepInSystemTray);

        vm.KeepInSystemTray = false;
        Assert.False(tray.IsVisible);
        Assert.False(settingsStore.Current.KeepInSystemTray);
        Assert.Equal(2, settingsStore.SaveCalls);
    }

    [Fact]
    public async Task SelectedMonitor_WithUnsupportedDdc_ShowsWarningBannerAndHidesEmptyStandardTabs()
    {
        var service = new FakeMonitorService();
        var monitor = new MonitorInfo(
            "mon-1",
            "Laptop Display",
            "Laptop Display",
            @"\\.\DISPLAY1",
            true,
            SupportsDdcCi: false,
            ErrorMessage: "Monitor did not respond to DDC/CI.");
        service.Monitors.Add(monitor);
        service.LoadResults["mon-1"] = new MonitorLoadResult(monitor, Array.Empty<VcpFeatureState>());

        var vm = new MainViewModel(service, new FakeSettingsStore(new AppSettings()), new FakeTrayService(), new FakeDialogService(true));
        await vm.InitializeAsync();

        Assert.True(vm.ShowDdcWarning);
        Assert.Contains("DDC/CI", vm.DdcWarningMessage);
        Assert.False(vm.HasDisplayTab);
        Assert.False(vm.HasColorTab);
        Assert.False(vm.HasInputAudioTab);
    }

    [Fact]
    public async Task SelectedMonitor_WithStandardAndVendorFeatures_PopulatesDynamicTabsCorrectly()
    {
        var service = new FakeMonitorService();
        var monitor = new MonitorInfo("mon-1", "DELL U2723QE", "DELL U2723QE", @"\\.\DISPLAY1", true);
        service.Monitors.Add(monitor);
        service.LoadResults["mon-1"] = new MonitorLoadResult(
            monitor,
            [
                new VcpFeatureState(0x10, "Brightness", VcpCategory.Display, VcpControlKind.Continuous, 70, 100, true, false, null, [], false, false),
                new VcpFeatureState(0x14, "Color Preset", VcpCategory.Color, VcpControlKind.NonContinuous, 0x05, 0x0D, true, false, null, [new VcpOption(0x05, "6500K (0x05)")], false, false),
                new VcpFeatureState(0x62, "Speaker Volume", VcpCategory.InputAudio, VcpControlKind.Continuous, 40, 100, true, false, null, [], false, false),
                new VcpFeatureState(0xE0, "Vendor Feature (0xE0)", VcpCategory.Advanced, VcpControlKind.Continuous, 1, 5, true, false, null, [], true, false)
            ]);

        var vm = new MainViewModel(service, new FakeSettingsStore(new AppSettings()), new FakeTrayService(), new FakeDialogService(true));
        await vm.InitializeAsync();

        Assert.False(vm.ShowDdcWarning);
        Assert.True(vm.HasDisplayTab);
        Assert.True(vm.HasColorTab);
        Assert.True(vm.HasInputAudioTab);
        Assert.Single(vm.DisplayFeatures);
        Assert.Single(vm.ColorFeatures);
        Assert.Single(vm.InputAudioFeatures);
        Assert.Single(vm.AdvancedFeatures);
    }

    [Fact]
    public async Task RefreshMonitorsAsync_OverlappingCalls_KeepsIsLoadingTrueUntilLatestCompletes()
    {
        var firstGate = new TaskCompletionSource<IReadOnlyList<MonitorInfo>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondGate = new TaskCompletionSource<IReadOnlyList<MonitorInfo>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var call = 0;

        var mon1 = new MonitorInfo("mon-1", "First Monitor", "First Monitor", @"\\.\DISPLAY1", true);
        var mon2 = new MonitorInfo("mon-2", "Second Monitor", "Second Monitor", @"\\.\DISPLAY2", true);

        var service = new FakeMonitorService
        {
            GetMonitorsHandler = _ => Interlocked.Increment(ref call) == 1 ? firstGate.Task : secondGate.Task
        };
        service.LoadResults["mon-1"] = new MonitorLoadResult(mon1, Array.Empty<VcpFeatureState>());
        service.LoadResults["mon-2"] = new MonitorLoadResult(mon2, Array.Empty<VcpFeatureState>());

        var vm = new MainViewModel(service, new FakeSettingsStore(new AppSettings()), new FakeTrayService(), new FakeDialogService(true));

        var refresh1 = vm.RefreshMonitorsAsync();
        var refresh2 = vm.RefreshMonitorsAsync();

        // First refresh finishes while second is still running -> IsLoading MUST remain true
        firstGate.SetResult([mon1]);
        await refresh1;

        Assert.True(vm.IsLoading);

        // Second refresh finishes -> IsLoading becomes false and latest monitor list wins
        secondGate.SetResult([mon2]);
        await refresh2;

        Assert.False(vm.IsLoading);
        Assert.Single(vm.Monitors);
        Assert.Equal("Second Monitor", vm.SelectedMonitor?.FriendlyName);
    }

    private sealed class FakeSettingsStore : ISettingsStore
    {
        public AppSettings Current { get; private set; }
        public int SaveCalls { get; private set; }

        public FakeSettingsStore(AppSettings initial) => Current = initial;

        public AppSettings Load() => Current;

        public void Save(AppSettings settings)
        {
            Current = settings;
            SaveCalls++;
        }
    }

    private sealed class FakeTrayService : ITrayService
    {
        public bool IsVisible { get; set; }
        public event EventHandler? ToggleWindowRequested { add { } remove { } }
        public event EventHandler? OpenRequested { add { } remove { } }
        public event EventHandler? ExitRequested { add { } remove { } }

        public void Dispose() { }
    }
}
