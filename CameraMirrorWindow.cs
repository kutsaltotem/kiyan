using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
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
    private readonly CancellationTokenSource lifetime = new();
    private static readonly TimeSpan StartupTimeout = TimeSpan.FromSeconds(10);
    private volatile bool closed;
    private Task? startup;
    private readonly MirrorBuffer frames = new();
    private volatile bool failed;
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
        Loaded += (_, _) =>
        {
            if (closed || startup is not null) return;
            open++;
            startup = StartAsync(lifetime.Token);
        };
        Closed += async (_, _) =>
        {
            closed = true;
            ClearPreview();
            lifetime.Cancel();
            if (startup is not null)
            {
                open--;
                await startup;
            }
            await StopAsync();
            lifetime.Dispose();
        };
    }

    private async Task StartAsync(CancellationToken stop)
    {
        try
        {
            var groups = await MediaRequest.RunAsync(token => MediaFrameSourceGroup.FindAllAsync().AsTask(token), StartupTimeout, stop);
            stop.ThrowIfCancellationRequested();
            var group = groups.FirstOrDefault(g => g.SourceInfos.Any(s => s.SourceKind == MediaFrameSourceKind.Color));
            if (group is null) { status.Text = Loc.T("Kamera bulunamadı"); return; }
            capture = new MediaCapture();
            capture.Failed += CaptureFailed;
            await MediaRequest.RunAsync(async token =>
            {
                await capture.InitializeAsync(new MediaCaptureInitializationSettings
                {
                    SourceGroup = group, SharingMode = MediaCaptureSharingMode.SharedReadOnly,
                    StreamingCaptureMode = StreamingCaptureMode.Video, MemoryPreference = MediaCaptureMemoryPreference.Cpu
                }).AsTask(token);
                return true;
            }, StartupTimeout, stop);
            stop.ThrowIfCancellationRequested();
            var source = capture.FrameSources.Values.First(s => s.Info.SourceKind == MediaFrameSourceKind.Color);
            reader = await MediaRequest.RunAsync(token =>
                capture.CreateFrameReaderAsync(source, Windows.Media.MediaProperties.MediaEncodingSubtypes.Bgra8).AsTask(token), StartupTimeout, stop);
            stop.ThrowIfCancellationRequested();
            reader.FrameArrived += FrameArrived;
            var result = await MediaRequest.RunAsync(token => reader.StartAsync().AsTask(token), StartupTimeout, stop);
            stop.ThrowIfCancellationRequested();
            if (result != MediaFrameReaderStartStatus.Success) throw new InvalidOperationException(result.ToString());
            status.Text = "";
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
        catch (Exception error) when (error is UnauthorizedAccessException or COMException or InvalidOperationException
            or OperationCanceledException or TimeoutException or ArgumentException or NotSupportedException)
        {
            await StopAsync();
            if (closed) return;
            status.Text = Loc.T("Kameraya erişilemedi (Ayarlar › Gizlilik › Kamera)");
            AppLog.Error("Kamera aynası açılamadı", error);
        }
    }

    private void CaptureFailed(MediaCapture sender, MediaCaptureFailedEventArgs args)
    {
        if (!closed && !failed) _ = Dispatcher.BeginInvoke(new Action(FailPreview));
    }

    private void ClearPreview()
    {
        view.Source = null;
        bitmap = null;
        frames.Clear();
    }

    private async void FailPreview()
    {
        if (closed || failed) return;
        failed = true;
        lifetime.Cancel();
        ClearPreview();
        status.Text = Loc.T("Kamera bağlantısı kesildi. Aynayı yeniden aç.");
        if (startup is not null) await startup;
        await StopAsync();
    }

    private async void FrameArrived(MediaFrameReader sender, MediaFrameArrivedEventArgs args)
    {
        if (closed || failed || !frames.TryBegin()) return;
        try
        {
            int width, height;
            byte[] pixels;
            using (var frame = sender.TryAcquireLatestFrame())
            {
                using var source = frame?.VideoMediaFrame?.SoftwareBitmap;
                if (source is null) return;
                using var converted = SoftwareBitmap.Convert(source, BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied);
                width = converted.PixelWidth;
                height = converted.PixelHeight;
                pixels = frames.GetPixels(width, height);
                converted.CopyToBuffer(System.Runtime.InteropServices.WindowsRuntime.WindowsRuntimeBufferExtensions.AsBuffer(pixels));
            }
            await Dispatcher.InvokeAsync(() =>
            {
                if (closed || failed) return;
                if (bitmap is null || bitmap.PixelWidth != width || bitmap.PixelHeight != height)
                {
                    bitmap = new WriteableBitmap(width, height, 96, 96, PixelFormats.Pbgra32, null);
                    view.Source = bitmap;
                }
                bitmap.WritePixels(new Int32Rect(0, 0, width, height), pixels, width * 4, 0);
            });
        }
        catch (Exception error) when (error is COMException or InvalidOperationException or ArgumentException
            or OverflowException or OperationCanceledException or NotSupportedException)
        {
            if (!closed && !failed) _ = Dispatcher.BeginInvoke(new Action(FailPreview));
        }
        finally { frames.End(); }
    }

    private async Task StopAsync()
    {
        var current = reader;
        var camera = capture;
        reader = null;
        capture = null;
        try
        {
            if (camera is not null) camera.Failed -= CaptureFailed;
            if (current is null) return;
            current.FrameArrived -= FrameArrived;
            await current.StopAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(2));
        }
        catch (Exception error) when (error is COMException or InvalidOperationException or OperationCanceledException or TimeoutException) { }
        finally
        {
            try { current?.Dispose(); }
            finally { camera?.Dispose(); }
        }
    }

    /// <summary>Adanın altına ortalı yerleştirir (fiziksel piksel sınırları ve DPI ile).</summary>
    internal void PlaceUnder(Rect islandBounds, double dpi)
    {
        Left = (islandBounds.Left + islandBounds.Width / 2) / dpi - Width / 2;
        Top = islandBounds.Bottom / dpi + 8;
    }
}

/// <summary>UI kopyası bitene kadar tek kareye izin verir. Görüntü belleğini pencereler arasında paylaşmaz.</summary>
internal sealed class MirrorBuffer
{
    private int busy;
    private byte[]? pixels;

    internal bool TryBegin() => Interlocked.CompareExchange(ref busy, 1, 0) == 0;
    internal void End() => Volatile.Write(ref busy, 0);
    internal void Clear() => Interlocked.Exchange(ref pixels, null);

    internal byte[] GetPixels(int width, int height)
    {
        int length = checked(width * height * 4);
        var current = pixels;
        if (current?.Length == length) return current;
        return pixels = new byte[length];
    }
}
