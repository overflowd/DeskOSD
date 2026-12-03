using DeskOSD.App.Services;
using DeskOSD.App.ViewModels;
using DeskOSD.Core.Models;
using DeskOSD.Core.Services;

namespace DeskOSD.Core.Tests.ViewModels;

public sealed class VcpFeatureViewModelTests
{
    [Fact]
    public async Task ContinuousSlider_RapidUpdatesAndFlush_WritesFinalValue()
    {
        var service = new FakeMonitorService();
        var dialog = new FakeDialogService(confirmResult: true);
        var state = new VcpFeatureState(
            Code: 0x10,
            Name: "Brightness",
            Category: VcpCategory.Display,
            ControlKind: VcpControlKind.Continuous,
            CurrentValue: 50,
            MaxValue: 100,
            IsReadable: true,
            RequiresConfirmation: false,
            ConfirmationMessage: null,
            Options: Array.Empty<VcpOption>(),
            IsVendorSpecific: false,
            IsFallbackUnverified: false);

        var vm = new VcpFeatureViewModel(
            "mon-1",
            state,
            service,
            dialog,
            _ => { },
            debounceDelay: TimeSpan.FromMilliseconds(200));

        vm.CurrentValue = 20;
        vm.CurrentValue = 40;
        vm.CurrentValue = 60;
        vm.CurrentValue = 85;

        await vm.FlushPendingWriteAsync();

        Assert.NotEmpty(service.Writes);
        Assert.Equal((byte)0x10, service.Writes[^1].Code);
        Assert.Equal((ushort)85, service.Writes[^1].Value);
    }

    [Fact]
    public async Task DiscreteInputSwitch_WhenUserCancelsConfirmation_RevertsSelectionWithoutWriting()
    {
        var service = new FakeMonitorService();
        var dialog = new FakeDialogService(confirmResult: false);
        var dp = new VcpOption(0x0F, "DisplayPort-1 (0x0F)");
        var hdmi = new VcpOption(0x11, "HDMI-1 (0x11)");
        var state = new VcpFeatureState(
            Code: 0x60,
            Name: "Input Source",
            Category: VcpCategory.InputAudio,
            ControlKind: VcpControlKind.NonContinuous,
            CurrentValue: 0x0F,
            MaxValue: 0x1B,
            IsReadable: true,
            RequiresConfirmation: true,
            ConfirmationMessage: "Switch input?",
            Options: [dp, hdmi],
            IsVendorSpecific: false,
            IsFallbackUnverified: false);

        var vm = new VcpFeatureViewModel("mon-1", state, service, dialog, _ => { });

        vm.SelectedOption = hdmi;
        await vm.WaitForPendingOperationsAsync();

        Assert.Equal(1, dialog.ConfirmCalls);
        Assert.Empty(service.Writes);
        Assert.Equal(dp, vm.SelectedOption);
    }

    [Fact]
    public async Task DiscreteChange_WhenWriteFails_RevertsToLastConfirmedValueAndReportsError()
    {
        var service = new FakeMonitorService { NextWriteResult = false };
        var dialog = new FakeDialogService(confirmResult: true);
        var srgb = new VcpOption(0x01, "sRGB (0x01)");
        var warm = new VcpOption(0x04, "5000K (Warm) (0x04)");
        string? lastStatus = null;

        var state = new VcpFeatureState(
            Code: 0x14,
            Name: "Color Preset",
            Category: VcpCategory.Color,
            ControlKind: VcpControlKind.NonContinuous,
            CurrentValue: 0x01,
            MaxValue: 0x0D,
            IsReadable: true,
            RequiresConfirmation: false,
            ConfirmationMessage: null,
            Options: [srgb, warm],
            IsVendorSpecific: false,
            IsFallbackUnverified: false);

        var vm = new VcpFeatureViewModel("mon-1", state, service, dialog, s => lastStatus = s);

        vm.SelectedOption = warm;
        await vm.WaitForPendingOperationsAsync();

        Assert.Single(service.Writes);
        Assert.Equal(srgb, vm.SelectedOption);
        Assert.False(string.IsNullOrWhiteSpace(lastStatus));
    }

    [Fact]
    public async Task PowerMode_OnStateDoesNotPrompt_StandbyPromptsConfirmation()
    {
        var service = new FakeMonitorService();
        var dialog = new FakeDialogService(confirmResult: true);
        var on = new VcpOption(0x01, "On (0x01)");
        var off = new VcpOption(0x04, "Off (DPM) (0x04)");

        var state = new VcpFeatureState(
            Code: 0xD6,
            Name: "Power Mode",
            Category: VcpCategory.InputAudio,
            ControlKind: VcpControlKind.NonContinuous,
            CurrentValue: 0x04,
            MaxValue: 0x05,
            IsReadable: true,
            RequiresConfirmation: true,
            ConfirmationMessage: "Turn off monitor?",
            Options: [on, off],
            IsVendorSpecific: false,
            IsFallbackUnverified: false);

        var vm = new VcpFeatureViewModel("mon-1", state, service, dialog, _ => { });

        // Changing to On (0x01) should NOT prompt
        vm.SelectedOption = on;
        await vm.WaitForPendingOperationsAsync();
        Assert.Equal(0, dialog.ConfirmCalls);

        // Changing to Off (0x04) MUST prompt
        vm.SelectedOption = off;
        await vm.WaitForPendingOperationsAsync();
        Assert.Equal(1, dialog.ConfirmCalls);
    }

    [Fact]
    public async Task WriteOnlyReset_ConfirmsBeforeSending()
    {
        var service = new FakeMonitorService();
        var dialog = new FakeDialogService(confirmResult: true);
        var state = new VcpFeatureState(
            Code: 0x04,
            Name: "Restore Factory Defaults",
            Category: VcpCategory.InputAudio,
            ControlKind: VcpControlKind.WriteOnly,
            CurrentValue: 0,
            MaxValue: 0,
            IsReadable: false,
            RequiresConfirmation: true,
            ConfirmationMessage: "Reset monitor?",
            Options: Array.Empty<VcpOption>(),
            IsVendorSpecific: false,
            IsFallbackUnverified: false,
            DefaultWriteValue: 1);

        var vm = new VcpFeatureViewModel("mon-1", state, service, dialog, _ => { });

        vm.ExecuteActionCommand.Execute(null);
        await vm.WaitForPendingOperationsAsync();

        Assert.Equal(1, dialog.ConfirmCalls);
        Assert.Single(service.Writes);
        Assert.Equal((byte)0x04, service.Writes[0].Code);
        Assert.Equal((ushort)1, service.Writes[0].Value);
    }

    [Fact]
    public void Constructor_CurrentValueExceedingMaxValue_ClampsWithoutWriting()
    {
        var service = new FakeMonitorService();
        var dialog = new FakeDialogService(confirmResult: true);
        var state = new VcpFeatureState(
            Code: 0x10,
            Name: "Brightness",
            Category: VcpCategory.Display,
            ControlKind: VcpControlKind.Continuous,
            CurrentValue: 120,
            MaxValue: 100,
            IsReadable: true,
            RequiresConfirmation: false,
            ConfirmationMessage: null,
            Options: Array.Empty<VcpOption>(),
            IsVendorSpecific: false,
            IsFallbackUnverified: false);

        var vm = new VcpFeatureViewModel("mon-1", state, service, dialog, _ => { });

        Assert.Equal((ushort)100, vm.CurrentValue);
        Assert.Empty(service.Writes);
    }

    [Fact]
    public async Task ContinuousSlider_StaleFailedWriteDoesNotRevertNewerValue()
    {
        var firstWriteGate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondWriteGate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var callIndex = 0;
        var service = new FakeMonitorService
        {
            SetVcpHandler = (_, _, _) =>
            {
                var idx = Interlocked.Increment(ref callIndex);
                return idx == 1 ? firstWriteGate.Task : secondWriteGate.Task;
            }
        };

        string? lastStatus = null;
        var state = new VcpFeatureState(
            Code: 0x10,
            Name: "Brightness",
            Category: VcpCategory.Display,
            ControlKind: VcpControlKind.Continuous,
            CurrentValue: 50,
            MaxValue: 100,
            IsReadable: true,
            RequiresConfirmation: false,
            ConfirmationMessage: null,
            Options: Array.Empty<VcpOption>(),
            IsVendorSpecific: false,
            IsFallbackUnverified: false);

        var vm = new VcpFeatureViewModel(
            "mon-1",
            state,
            service,
            new FakeDialogService(true),
            s => lastStatus = s,
            debounceDelay: TimeSpan.Zero);

        // Start write #1 (40), which hangs until we release firstWriteGate
        vm.CurrentValue = 40;
        await Task.Delay(20);

        // User drags to 85 while write #1 is still in flight; flush starts write #2
        vm.CurrentValue = 85;
        var flushTask = vm.FlushPendingWriteAsync();
        await Task.Delay(20);

        // Now stale write #1 completes with failure while write #2 is still in flight
        firstWriteGate.SetResult(false);
        await Task.Delay(20);

        // MUST NOT snap the active drag value (85) back to 50 or show stale failure
        Assert.Equal((ushort)85, vm.CurrentValue);
        Assert.DoesNotContain("Failed", lastStatus ?? string.Empty);

        secondWriteGate.SetResult(true);
        await flushTask;

        Assert.Equal((ushort)85, vm.CurrentValue);
        Assert.Contains("Set Brightness to 85", lastStatus ?? string.Empty);
    }

    internal sealed class FakeDialogService : IDialogService
    {
        private readonly bool _confirmResult;
        public int ConfirmCalls { get; private set; }

        public FakeDialogService(bool confirmResult) => _confirmResult = confirmResult;

        public bool Confirm(string title, string message)
        {
            ConfirmCalls++;
            return _confirmResult;
        }
    }

    internal sealed class FakeMonitorService : IMonitorService
    {
        public bool NextWriteResult { get; set; } = true;
        public Func<string, byte, ushort, Task<bool>>? SetVcpHandler { get; set; }
        public Func<CancellationToken, Task<IReadOnlyList<MonitorInfo>>>? GetMonitorsHandler { get; set; }
        public List<(string MonitorId, byte Code, ushort Value)> Writes { get; } = [];
        public int SaveCalls { get; private set; }
        public List<MonitorInfo> Monitors { get; } = [];
        public Dictionary<string, MonitorLoadResult> LoadResults { get; } = new();

        public Task<IReadOnlyList<MonitorInfo>> GetMonitorsAsync(CancellationToken cancellationToken = default) =>
            GetMonitorsHandler is not null
                ? GetMonitorsHandler(cancellationToken)
                : Task.FromResult<IReadOnlyList<MonitorInfo>>(Monitors);

        public Task<MonitorLoadResult> LoadMonitorFeaturesAsync(string monitorId, CancellationToken cancellationToken = default) =>
            Task.FromResult(LoadResults[monitorId]);

        public Task<VcpReadResult> ReadRawVcpAsync(string monitorId, byte vcpCode, CancellationToken cancellationToken = default) =>
            Task.FromResult(new VcpReadResult(true, 42, 100, true));

        public Task<bool> SetVcpAsync(string monitorId, byte vcpCode, ushort value, bool coalesce = false, CancellationToken cancellationToken = default)
        {
            Writes.Add((monitorId, vcpCode, value));
            return SetVcpHandler is not null
                ? SetVcpHandler(monitorId, vcpCode, value)
                : Task.FromResult(NextWriteResult);
        }

        public Task<bool> SaveCurrentSettingsAsync(string monitorId, CancellationToken cancellationToken = default)
        {
            SaveCalls++;
            return Task.FromResult(true);
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
