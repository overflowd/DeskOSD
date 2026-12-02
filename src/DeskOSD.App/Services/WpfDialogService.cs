using System.Windows;

namespace DeskOSD.App.Services;

public sealed class WpfDialogService : IDialogService
{
    public bool Confirm(string title, string message)
    {
        var result = System.Windows.MessageBox.Show(
            message,
            title,
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning,
            MessageBoxResult.No);

        return result == MessageBoxResult.Yes;
    }
}
