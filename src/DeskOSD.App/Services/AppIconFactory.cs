using System.Drawing;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DeskOSD.App.Services;

internal static class AppIconFactory
{
    private static readonly Uri IconResourceUri = new("pack://application:,,,/DeskOSD;component/Assets/deskosd.ico", UriKind.Absolute);

    public static Icon CreateMonitorIcon(int size = 32)
    {
        var resource = System.Windows.Application.GetResourceStream(IconResourceUri);
        if (resource is not null)
        {
            using var stream = resource.Stream;
            using var icon = new Icon(stream, new System.Drawing.Size(size, size));
            return (Icon)icon.Clone();
        }

        return (Icon)SystemIcons.Application.Clone();
    }

    public static ImageSource CreateWindowIconSource()
    {
        var decoder = BitmapDecoder.Create(
            IconResourceUri,
            BitmapCreateOptions.PreservePixelFormat,
            BitmapCacheOption.OnLoad);

        var bestFrame = decoder.Frames
            .OrderByDescending(f => f.PixelWidth)
            .First();

        bestFrame.Freeze();
        return bestFrame;
    }
}
