using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Graphics.Imaging;
using Windows.Media.Capture;
using Windows.Media.Capture.Frames;

namespace Kiyan;

/// <summary>
/// Kamera aynası (NotchNook “Mirror” benzeri): adanın altında küçük, ayna çevrilmiş canlı önizleme. Görüntü kaydedilmez,
/// hiçbir yere gönderilmez; pencere kapanınca kamera bırakılır.
/// </summary>
internal sealed class CameraMirrorWindow : Window
{
    private readonly Image view = new() { Stretch = Stretch.UniformToFill, RenderTransformOrigin = new Point(.5, .5), RenderTransform = new ScaleTransform(-1, 1) };
    private readonly TextBlock status = new() { Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, FontSize = 12 };
    private MediaCapture? capture;
    private MediaFrameReader? reader;
    private WriteableBitmap? bitmap;
    private bool busy;
    private static int open;

    /// <summary>Ayna açıkken kamera kullanımda sayılır (Windows gizlilik kaydı her sürümde güncellenmiyor).</summary>
    internal static bool IsOpen => open > 0;

    internal CameraMirrorWindow()
    {
        Title = "Kiyan · Ayna";
        WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; AllowsTransparency = true; Background = Brushes.Transparent;
        Topmost = true; ShowInTaskbar = false; ShowActivated = false; Width = 260; Height = 170;
        var frame = new Border { CornerRadius = new CornerRadius(18), Background = Brushes.Black, ClipToBounds = true, Cursor = System.Windows.Input.Cursors.Hand,
            ToolTip = Loc.T("Kapatmak için tıkla") };
        var host = new Grid();
        host.Children.Add(view);
        host.Children.Add(status);
        frame.Child = host;
        frame.Clip = new RectangleGeometry(new Rect(0, 0, Width, Height), 18, 18);
        frame.MouseLeftButtonUp += (_, _) => Close();
        Content = frame;
        status.Text = Loc.T("Kamera açılıyor…");
        Loaded += async (_, _) => { open++; await StartAsync(); };
        Closed += async (_, _) => { open = Math.Max(0, open - 1); await StopAsync(); };
    }

    private async Task StartAsync()
    {
        try
        {
            var groups = await MediaFrameSourceGroup.FindAllAsync();
            var group = groups.FirstOrDefault(g => g.SourceInfos.Any(s => s.SourceKind == MediaFrameSourceKind.Color));
            if (group is null) { status.Text = Loc.T("Kamera bulunamadı"); return; }
            capture = new MediaCapture();
            await capture.InitializeAsync(new MediaCaptureInitializationSettings
            {
                SourceGroup = group, SharingMode = MediaCaptureSharingMode.SharedReadOnly,
                StreamingCaptureMode = StreamingCaptureMode.Video, MemoryPreference = MediaCaptureMemoryPreference.Cpu
            });
            var source = capture.FrameSources.Values.First(s => s.Info.SourceKind == MediaFrameSourceKind.Color);
            reader = await capture.CreateFrameReaderAsync(source, Windows.Media.MediaProperties.MediaEncodingSubtypes.Bgra8);
            reader.FrameArrived += FrameArrived;
            await reader.StartAsync();
            status.Text = "";
        }
        catch (Exception error) when (error is UnauthorizedAccessException or COMException or InvalidOperationException)
        {
            status.Text = Loc.T("Kameraya erişilemedi (Ayarlar › Gizlilik › Kamera)");
            AppLog.Error("Kamera aynası açılamadı", error);
        }
    }

    private void FrameArrived(MediaFrameReader sender, MediaFrameArrivedEventArgs args)
    {
        if (busy) return;
        using var frame = sender.TryAcquireLatestFrame();
        var source = frame?.VideoMediaFrame?.SoftwareBitmap;
        if (source is null) return;
        busy = true;
        var converted = SoftwareBitmap.Convert(source, BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied);
        int width = converted.PixelWidth, height = converted.PixelHeight;
        var pixels = new byte[width * height * 4];
        converted.CopyToBuffer(System.Runtime.InteropServices.WindowsRuntime.WindowsRuntimeBufferExtensions.AsBuffer(pixels));
        converted.Dispose();
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (bitmap is null || bitmap.PixelWidth != width || bitmap.PixelHeight != height)
            {
                bitmap = new WriteableBitmap(width, height, 96, 96, PixelFormats.Pbgra32, null);
                view.Source = bitmap;
            }
            bitmap.WritePixels(new Int32Rect(0, 0, width, height), pixels, width * 4, 0);
            busy = false;
        }));
    }

    private async Task StopAsync()
    {
        try
        {
            if (reader is not null) { reader.FrameArrived -= FrameArrived; await reader.StopAsync(); reader.Dispose(); }
        }
        catch (Exception error) when (error is COMException or InvalidOperationException or ObjectDisposedException) { }
        capture?.Dispose();
        reader = null;
        capture = null;
    }

    /// <summary>Adanın altına ortalı yerleştirir (fiziksel piksel sınırları ve DPI ile).</summary>
    internal void PlaceUnder(Rect islandBounds, double dpi)
    {
        Left = (islandBounds.Left + islandBounds.Width / 2) / dpi - Width / 2;
        Top = islandBounds.Bottom / dpi + 8;
    }
}
