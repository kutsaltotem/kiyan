using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Kiyan;

/// <summary>Kiyan'ın kendi simgesi: pencereler, sistem tepsisi ve kısayollar aynı dosyayı kullanır.</summary>
internal static class AppIdentity
{
    private static readonly Uri IconUri = new("pack://application:,,,/Assets/Kiyan.ico", UriKind.Absolute);
    private static ImageSource? image;

    internal static ImageSource? WindowIcon
    {
        get
        {
            if (image is not null) return image;
            try
            {
                var decoder = BitmapDecoder.Create(IconUri, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                BitmapFrame? best = null;
                foreach (var frame in decoder.Frames)
                    if (best is null || frame.PixelWidth > best.PixelWidth) best = frame;
                best?.Freeze();
                image = best;
            }
            catch (Exception error) when (error is System.IO.IOException or NotSupportedException or InvalidOperationException) { }
            return image;
        }
    }

    /// <summary>İstenen piksel boyutuna en yakın tepsi simgesi.</summary>
    internal static System.Drawing.Icon TrayIcon(int size)
    {
        try
        {
            var info = Application.GetResourceStream(IconUri);
            if (info is not null)
            {
                using var stream = info.Stream;
                return new System.Drawing.Icon(stream, size, size);
            }
        }
        catch (Exception error) when (error is System.IO.IOException or ArgumentException or InvalidOperationException) { }
        return (System.Drawing.Icon)System.Drawing.SystemIcons.Application.Clone();
    }

    internal static void Apply(Window window)
    {
        if (WindowIcon is { } icon) window.Icon = icon;
    }
}
