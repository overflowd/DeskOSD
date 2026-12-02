namespace DeskOSD.App.Services;

public interface ITrayService : IDisposable
{
    bool IsVisible { get; set; }
    event EventHandler? ToggleWindowRequested;
    event EventHandler? OpenRequested;
    event EventHandler? ExitRequested;
}
