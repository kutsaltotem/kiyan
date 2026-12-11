using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Imaging;

namespace Kiyan;

/// <summary>
/// Ekran görüntüsü etkinliği ve görselden metin: Ekran görüntüleri klasörüne yeni görsel düşünce kapsülde kısa bildirim;
/// tıklanınca görsel rafa eklenir ve pano sekmesinde açılır. Görsel kartında “Metni kopyala” yerleşik OCR'ı kullanır.
/// </summary>
public partial class CapsuleWindow
{
    private FileSystemWatcher? screenshotWatcher;
    private Action? noticeAction;
    private string? lastScreenshot;

    private void InitializeScreenshots()
    {
        Loaded += (_, _) => UpdateScreenshotWatcher();
        Closed += (_, _) => { screenshotWatcher?.Dispose(); screenshotWatcher = null; };
    }

    internal static string ScreenshotFolder =>
        SHGetKnownFolderPath(new Guid("b7bede81-df94-4682-a7d8-57a52620b86f"), 0, IntPtr.Zero, out var path) == 0 && path is not null
            ? path : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Screenshots");

    private void UpdateScreenshotWatcher()
    {
        bool wanted = preferences.ScreenshotNotice && !IsDemo && Directory.Exists(ScreenshotFolder);
        if (!wanted) { screenshotWatcher?.Dispose(); screenshotWatcher = null; return; }
        if (screenshotWatcher is not null) return;
        try
        {
            screenshotWatcher = new FileSystemWatcher(ScreenshotFolder, "*.png") { NotifyFilter = NotifyFilters.FileName, EnableRaisingEvents = true };
            screenshotWatcher.Created += (_, e) => Dispatcher.BeginInvoke(new Action(async () => await AnnounceScreenshotAsync(e.FullPath)));
        }
        catch (Exception error) when (error is IOException or ArgumentException or UnauthorizedAccessException)
        {
            AppLog.Error("Ekran görüntüsü klasörü izlenemedi", error);
            screenshotWatcher = null;
        }
    }

    private async Task AnnounceScreenshotAsync(string path)
    {
        if (path == lastScreenshot) return;
        lastScreenshot = path;
        await Task.Delay(450);
        ShowNotice(Glyphs.Image, Loc.T("Ekran görüntüsü · rafa almak için tıkla"), milliseconds: 5000,
            onClick: () => AddScreenshotToShelf(path));
    }

    internal void AddScreenshotToShelf(string path)
    {
        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.UriSource = new Uri(path);
            image.EndInit();
            image.Freeze();
            if (ClipEntry.FromImage(image) is not { } entry) return;
            if (!TryClipboard(() => shelf.Add(entry), "Pano kaydı alınamadı.")) return;
            SelectPane(ClipboardPane);
            ClipFilter.SelectedIndex = 0;
            RefreshClips();
            ClipList.SelectedIndex = 0;
            ClipStatus.Text = Loc.T("Ekran görüntüsü rafta · metni okumak için “Metni kopyala”");
        }
        catch (Exception error) when (error is IOException or NotSupportedException or UnauthorizedAccessException or InvalidOperationException)
        {
            AppLog.Error("Ekran görüntüsü okunamadı", error);
        }
    }

    private async void CopyClipText(object sender, RoutedEventArgs e)
    {
        if (ClipList.SelectedItem is not ClipEntry { Png: { } png }) return;
        ClipOcr.IsEnabled = false;
        ClipStatus.Text = Loc.T("Metin okunuyor…");
        try
        {
            var result = await TextRecognition.ReadAsync(png);
            if (result is null) { ClipStatus.Text = Loc.T("Windows'ta OCR dili yüklü değil"); return; }
            if (result.Text.Length == 0) { ClipStatus.Text = Loc.T("Görselde metin bulunamadı"); return; }
            var entry = ClipEntry.FromText(result.Text);
            TryClipboard(() =>
            {
                if (entry is not null) { clipboard.Write(entry); lastClipboardSequence = clipboard.Sequence; shelf.Add(entry); RefreshClips(); }
                ClipStatus.Text = (Loc.Language == UiLanguage.English ? $"Text copied · {result.Lines} lines · " : $"Metin kopyalandı · {result.Lines} satır · ") + result.Language;
            }, "Windows panosuna kopyalanamadı.");
        }
        catch (Exception error) when (error is COMException or ArgumentException or InvalidOperationException or UnauthorizedAccessException)
        {
            AppLog.Error("OCR başarısız", error);
            ClipStatus.Text = Loc.T("Metin okunamadı");
        }
        finally { UpdateClipButtons(); }
    }

    private void ShowClipQr(object sender, RoutedEventArgs e)
    {
        if (ClipList.SelectedItem is not ClipEntry { Kind: ClipKind.Link, Text: { } link }) return;
        ClipQrImage.Source = QrImage(link.Trim());
        ClipQrText.Text = link.Trim();
        ClipQrView.Visibility = Visibility.Visible;
    }

    private void HideClipQr(object sender, System.Windows.Input.MouseButtonEventArgs e) => ClipQrView.Visibility = Visibility.Collapsed;

    /// <summary>Çevrimdışı QR üretimi (QRCoder, MIT).</summary>
    internal static BitmapSource QrImage(string text)
    {
        using var generator = new QRCoder.QRCodeGenerator();
        using var data = generator.CreateQrCode(text, QRCoder.QRCodeGenerator.ECCLevel.M);
        byte[] png = new QRCoder.PngByteQRCode(data).GetGraphic(8);
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.StreamSource = new MemoryStream(png);
        image.EndInit();
        image.Freeze();
        return image;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id, uint flags, IntPtr token, out string? path);
}
