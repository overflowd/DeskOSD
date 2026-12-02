using DeskOSD.App.Helpers;
using DeskOSD.App.Services;
using DeskOSD.Core.Mccs;
using DeskOSD.Core.Models;
using DeskOSD.Core.Services;

namespace DeskOSD.App.ViewModels;

public sealed class VcpFeatureViewModel : ObservableObject, IDisposable
{
    private readonly string _monitorId;
    private readonly IMonitorService _monitorService;
    private readonly IDialogService _dialogService;
    private readonly Action<string> _reportStatus;
    private readonly TimeSpan _debounceDelay;
    private readonly ushort _defaultWriteValue;

    private ushort _currentValue;
    private ushort _lastConfirmedValue;
    private VcpOption? _selectedOption;
    private string _numericInputText;
    private bool _isBusy;
    private bool _isEnabledByDependency = true;
    private string? _dependencyHint;
    private bool _suppressWrite;
    private bool _hasPendingSliderWrite;
    private bool _disposed;
    private long _sliderWriteSequence;
    private CancellationTokenSource? _debounceCts;
    private Task _pendingOperation = Task.CompletedTask;

    public byte Code { get; }
    public string CodeHex => $"0x{Code:X2}";
    public string Name { get; }
    public string? Description { get; }
    public bool HasDescription => !string.IsNullOrWhiteSpace(Description);
    public VcpCategory Category { get; }
    public VcpControlKind ControlKind { get; }
    public ushort MaxValue { get; }
    public bool IsVendorSpecific { get; }
    public bool IsFallbackUnverified { get; }
    public IReadOnlyList<VcpOption> Options { get; }

    public AsyncRelayCommand ApplyNumericCommand { get; }
    public AsyncRelayCommand ExecuteActionCommand { get; }

    public event EventHandler<ushort>? ValueConfirmed;

    public VcpFeatureViewModel(
        string monitorId,
        VcpFeatureState state,
        IMonitorService monitorService,
        IDialogService dialogService,
        Action<string> reportStatus,
        TimeSpan? debounceDelay = null)
    {
        _monitorId = monitorId;
        _monitorService = monitorService;
        _dialogService = dialogService;
        _reportStatus = reportStatus;
        _debounceDelay = debounceDelay ?? TimeSpan.FromMilliseconds(70);
        _defaultWriteValue = state.DefaultWriteValue;

        Code = state.Code;
        Name = state.Name;
        Description = state.Description;
        Category = state.Category;
        ControlKind = state.ControlKind;
        MaxValue = state.MaxValue == 0 ? (ushort)100 : state.MaxValue;
        IsVendorSpecific = state.IsVendorSpecific;
        IsFallbackUnverified = state.IsFallbackUnverified;
        Options = state.Options;

        _currentValue = ControlKind == VcpControlKind.Continuous
            ? Math.Min(state.CurrentValue, MaxValue)
            : state.CurrentValue;
        _lastConfirmedValue = _currentValue;
        _numericInputText = state.IsReadable ? state.CurrentValue.ToString() : "0";
        _selectedOption = Options.FirstOrDefault(o => o.Value == state.CurrentValue) ?? Options.FirstOrDefault();

        ApplyNumericCommand = new AsyncRelayCommand(ApplyNumericAsync);
        ExecuteActionCommand = new AsyncRelayCommand(ExecuteActionAsync);
    }

    public ushort CurrentValue
    {
        get => _currentValue;
        set
        {
            var clamped = Math.Min(value, MaxValue);
            if (!SetProperty(ref _currentValue, clamped))
            {
                return;
            }

            OnPropertyChanged(nameof(CurrentValueLabel));

            if (!_suppressWrite && ControlKind == VcpControlKind.Continuous)
            {
                ScheduleDebouncedSliderWrite(clamped);
            }
        }
    }

    public string CurrentValueLabel =>
        ControlKind == VcpControlKind.FallbackNumeric
            ? $"Current: {MccsCatalog.FormatOptionLabel(Code, _currentValue)}"
            : _currentValue.ToString();

    public VcpOption? SelectedOption
    {
        get => _selectedOption;
        set
        {
            if (value is null || EqualityComparer<VcpOption>.Default.Equals(_selectedOption, value))
            {
                return;
            }

            var previous = _selectedOption;
            _selectedOption = value;
            OnPropertyChanged();

            if (!_suppressWrite && ControlKind == VcpControlKind.NonContinuous)
            {
                _pendingOperation = ApplyDiscreteSelectionAsync(value, previous);
            }
        }
    }

    public string NumericInputText
    {
        get => _numericInputText;
        set => SetProperty(ref _numericInputText, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                OnPropertyChanged(nameof(IsControlEnabled));
            }
        }
    }

    public bool IsEnabledByDependency
    {
        get => _isEnabledByDependency;
        private set
        {
            if (SetProperty(ref _isEnabledByDependency, value))
            {
                OnPropertyChanged(nameof(IsControlEnabled));
            }
        }
    }

    public bool IsControlEnabled => !IsBusy && IsEnabledByDependency;

    public string? DependencyHint
    {
        get => _dependencyHint;
        private set
        {
            if (SetProperty(ref _dependencyHint, value))
            {
                OnPropertyChanged(nameof(HasDependencyHint));
            }
        }
    }

    public bool HasDependencyHint => !string.IsNullOrWhiteSpace(_dependencyHint);

    public void SetDependencyState(bool isEnabled, string? hint = null)
    {
        IsEnabledByDependency = isEnabled;
        DependencyHint = isEnabled ? null : hint;
    }

    public void UpdateFromHardware(ushort value)
    {
        if (_disposed)
        {
            return;
        }

        var clamped = ControlKind == VcpControlKind.Continuous ? Math.Min(value, MaxValue) : value;
        _suppressWrite = true;
        try
        {
            _lastConfirmedValue = clamped;
            SetProperty(ref _currentValue, clamped, nameof(CurrentValue));
            OnPropertyChanged(nameof(CurrentValueLabel));
        }
        finally
        {
            _suppressWrite = false;
        }
    }

    public async Task FlushPendingWriteAsync()
    {
        CancelDebounceTimer();
        if (ControlKind == VcpControlKind.Continuous && _hasPendingSliderWrite)
        {
            var target = _currentValue;
            var seq = Interlocked.Increment(ref _sliderWriteSequence);
            _hasPendingSliderWrite = false;
            var task = WriteContinuousValueAsync(target, seq);
            _pendingOperation = task;
            await task;
            return;
        }

        await WaitForPendingOperationsAsync();
    }

    public Task WaitForPendingOperationsAsync() => _pendingOperation;

    private void ScheduleDebouncedSliderWrite(ushort targetValue)
    {
        _hasPendingSliderWrite = true;
        var seq = Interlocked.Increment(ref _sliderWriteSequence);
        CancelDebounceTimer();

        var cts = new CancellationTokenSource();
        _debounceCts = cts;

        _pendingOperation = DebouncedWriteAsync(targetValue, seq, cts.Token);
    }

    private async Task DebouncedWriteAsync(ushort targetValue, long sequence, CancellationToken token)
    {
        try
        {
            if (_debounceDelay > TimeSpan.Zero)
            {
                await Task.Delay(_debounceDelay, token);
            }
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (token.IsCancellationRequested || _disposed || sequence != Interlocked.Read(ref _sliderWriteSequence))
        {
            return;
        }

        _hasPendingSliderWrite = false;
        await WriteContinuousValueAsync(targetValue, sequence);
    }

    private async Task WriteContinuousValueAsync(ushort targetValue, long sequence)
    {
        try
        {
            var ok = await _monitorService.SetVcpAsync(_monitorId, Code, targetValue, coalesce: true);
            if (_disposed || sequence != Interlocked.Read(ref _sliderWriteSequence))
            {
                return;
            }

            if (ok)
            {
                _lastConfirmedValue = targetValue;
                _reportStatus($"Set {Name} to {targetValue}.");
            }
            else
            {
                RevertContinuousValue();
                _reportStatus($"Failed to set {Name}. Reverted to {_lastConfirmedValue}.");
            }
        }
        catch (OperationCanceledException)
        {
            // Ignore cancellation on monitor refresh/dispose
        }
        catch (Exception ex)
        {
            if (_disposed || sequence != Interlocked.Read(ref _sliderWriteSequence))
            {
                return;
            }

            RevertContinuousValue();
            _reportStatus($"Error setting {Name}: {ex.Message}");
        }
    }

    private async Task ApplyDiscreteSelectionAsync(VcpOption target, VcpOption? previous)
    {
        // Yield out of WPF BindingExpression.UpdateSource() so reverting SelectedOption
        // on cancel or failure is never ignored by the ComboBox binding.
        await Task.Yield();

        if (_disposed)
        {
            return;
        }

        if (MccsCatalog.RequiresConfirmationForValue(Code, target.Value))
        {
            var message = MccsCatalog.GetConfirmationMessage(Code, target.Value);
            if (!_dialogService.Confirm($"Confirm {Name}", message))
            {
                RevertSelectedOption(previous);
                return;
            }
        }

        IsBusy = true;
        try
        {
            var ok = await _monitorService.SetVcpAsync(_monitorId, Code, target.Value, coalesce: false);
            if (ok)
            {
                _lastConfirmedValue = target.Value;
                _suppressWrite = true;
                try
                {
                    SetProperty(ref _currentValue, target.Value, nameof(CurrentValue));
                    OnPropertyChanged(nameof(CurrentValueLabel));
                }
                finally
                {
                    _suppressWrite = false;
                }

                _reportStatus($"Set {Name} to {target.Label}.");
                ValueConfirmed?.Invoke(this, target.Value);
            }
            else
            {
                RevertSelectedOption(previous);
                _reportStatus($"Monitor rejected {Name} = {target.Label}. Reverted.");
            }
        }
        catch (Exception ex)
        {
            RevertSelectedOption(previous);
            _reportStatus($"Error setting {Name}: {ex.Message}");
        }
        finally
        {
            IsBusy = false;
        }
    }

    private Task ApplyNumericAsync()
    {
        var task = ApplyNumericCoreAsync();
        _pendingOperation = task;
        return task;
    }

    private async Task ApplyNumericCoreAsync()
    {
        if (!HexParser.TryParseUShort(NumericInputText, out var targetValue))
        {
            _reportStatus($"Invalid value for {Name}. Use decimal (e.g. 50) or hex (e.g. 0x11).");
            return;
        }

        if (MccsCatalog.RequiresConfirmationForValue(Code, targetValue))
        {
            var message = MccsCatalog.GetConfirmationMessage(Code, targetValue);
            if (!_dialogService.Confirm($"Confirm {Name}", message))
            {
                return;
            }
        }

        IsBusy = true;
        try
        {
            var ok = await _monitorService.SetVcpAsync(_monitorId, Code, targetValue, coalesce: false);
            if (ok)
            {
                _lastConfirmedValue = targetValue;
                _suppressWrite = true;
                try
                {
                    SetProperty(ref _currentValue, targetValue, nameof(CurrentValue));
                    OnPropertyChanged(nameof(CurrentValueLabel));
                }
                finally
                {
                    _suppressWrite = false;
                }

                _reportStatus($"Applied {Name} = {targetValue}.");
                ValueConfirmed?.Invoke(this, targetValue);
            }
            else
            {
                _reportStatus($"Monitor rejected {Name} = {targetValue}.");
            }
        }
        catch (Exception ex)
        {
            _reportStatus($"Error applying {Name}: {ex.Message}");
        }
        finally
        {
            IsBusy = false;
        }
    }

    private Task ExecuteActionAsync()
    {
        var task = ExecuteActionCoreAsync();
        _pendingOperation = task;
        return task;
    }

    private async Task ExecuteActionCoreAsync()
    {
        if (MccsCatalog.RequiresConfirmationForValue(Code, _defaultWriteValue))
        {
            var message = MccsCatalog.GetConfirmationMessage(Code, _defaultWriteValue);
            if (!_dialogService.Confirm($"Confirm {Name}", message))
            {
                return;
            }
        }

        IsBusy = true;
        try
        {
            var ok = await _monitorService.SetVcpAsync(_monitorId, Code, _defaultWriteValue, coalesce: false);
            _reportStatus(ok
                ? $"Executed {Name}."
                : $"Monitor rejected {Name}.");
        }
        catch (Exception ex)
        {
            _reportStatus($"Error executing {Name}: {ex.Message}");
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void RevertContinuousValue()
    {
        _suppressWrite = true;
        try
        {
            SetProperty(ref _currentValue, _lastConfirmedValue, nameof(CurrentValue));
            OnPropertyChanged(nameof(CurrentValueLabel));
        }
        finally
        {
            _suppressWrite = false;
        }
    }

    private void RevertSelectedOption(VcpOption? previous)
    {
        _suppressWrite = true;
        try
        {
            _selectedOption = previous ?? Options.FirstOrDefault(o => o.Value == _lastConfirmedValue);
            OnPropertyChanged(nameof(SelectedOption));
        }
        finally
        {
            _suppressWrite = false;
        }
    }

    private void CancelDebounceTimer()
    {
        if (_debounceCts is not null)
        {
            _debounceCts.Cancel();
            _debounceCts.Dispose();
            _debounceCts = null;
        }
    }

    public void Dispose()
    {
        _disposed = true;
        CancelDebounceTimer();
    }
}
