using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Screen = System.Windows.Forms.Screen;

namespace Kiyan;

internal static class SelfTest
{
    internal static async Task<int> RunAsync(string folder)
    {
        Directory.CreateDirectory(folder);
        var results = new List<string>();
        int exit = 0;
        CapsuleWindow? window = null;
        try
        {
            const int left = 2560, right = 4480, bottom = 1080;
            Require(Native.Covers(left, 0, right, bottom, left, 0, right, bottom), "İkinci ekranda tam ekran");
            Require(!Native.Covers(left, 0, right, bottom, 0, 0, 2560, 1440), "Ana ekran ikinci ekrana karışmaz");
            Require(!Native.Covers(left, 0, right, bottom, left, 0, right, 1032), "Çalışma alanı tam ekran sayılmaz");
            Require(Native.Anchor(2560, 0, 4480, 1032, 404, 255, 8, DockEdge.Right) == (4068, 388), "Sağ ekran sabitleme");
            Require(Native.Anchor(2560, 0, 4480, 1032, 52, 46, 8, DockEdge.Left) == (2568, 493), "Sol ekran sabitleme");
            foreach (var screen in Screen.AllScreens)
                results.Add($"Ekran: {screen.DeviceName} {screen.Bounds.Width}x{screen.Bounds.Height}, ana={screen.Primary}");

            try
            {
                var windows = new WindowsMedia();
                var track = await windows.ReadAsync().WaitAsync(TimeSpan.FromSeconds(8));
                results.Add(track.Title == "Etkin medya yok" ? "Windows SMTC okundu, etkin oturum yok." : "Windows SMTC okundu, gerçek medya oturumu bulundu.");
            }
            catch (Exception error) { results.Add("Windows SMTC doğrulanamadı: " + error.GetType().Name); }

            try
            {
                var realAudio = new WindowsAudio().Read();
                Require(realAudio.Percent is >= 0 and <= 100, "Ses seviyesi aralığı");
                results.Add("Windows Core Audio varsayılan çıkışı salt okunur doğrulandı.");
            }
            catch (Exception error) { results.Add("Windows Core Audio doğrulanamadı: " + error.GetType().Name); }
            var clock = Stopwatch.StartNew();
            TimeSpan elapsed = TimeSpan.Zero;
            var demoAudio = new DemoAudio();
            window = new CapsuleWindow(new DemoMedia(), test: true, new TimerState(() => elapsed), demoAudio);
            window.Show();
            await window.RefreshAsync();
            await Task.Delay(80);
            Require(window.TrackTitle.Text == "Kıyı Işıkları", "Sentetik ilk parça");
            Click(window.Header);
            await Task.Delay(320);
            Require(window.ActualWidth > 345 && window.Panel.IsVisible, "Kapsül animasyonla açıldı");
            Click(window.Next);
            Require(window.TrackTitle.Text == "Cam Dalga", "İleri düğmesi");
            Click(window.Previous);
            Require(window.TrackTitle.Text == "Kıyı Işıkları", "Geri düğmesi");
            Click(window.Play);
            Require(Equals(window.Play.Content, "Oynat"), "Duraklat düğmesi");
            Click(window.Play);
            Require(Equals(window.Play.Content, "Duraklat"), "Oynat düğmesi");
            Require(window.Timeline.IsEnabled && window.Timeline.Maximum == 185, "Zaman çizgisi");
            window.Timeline.Value = 95;
            await window.CommitSeekAsync();
            Require(window.TimeCurrent.Text == "1:35", "Sarma komutu");
            Click(window.Source);
            Require(window.TrackTitle.Text == "Akşam Sinyali", "Kaynak değişimi");
            Click(window.Source);
            Require(window.TrackTitle.Text == "Kıyı Işıkları", "Kaynak sırası");
            var artwork = new RenderTargetBitmap((int)Math.Ceiling(window.ActualWidth), (int)Math.Ceiling(window.ActualHeight),
                96, 96, PixelFormats.Pbgra32);
            artwork.Render(window.Shell);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(artwork));
            using (var file = File.Create(Path.Combine(folder, "kiyan-demo.png"))) encoder.Save(file);
            Click(window.TimerTab);
            Click(window.FocusPreset);
            Require(window.TimerTime.Text == "25:00", "25 dakika önayarı");
            Click(window.TimerToggle);
            elapsed += TimeSpan.FromMinutes(25);
            window.RefreshTimer();
            Require(window.LastLap.Text == "Süre doldu", "Geri sayım bitti");
            Click(window.StopwatchMode);
            Click(window.TimerToggle);
            elapsed += TimeSpan.FromSeconds(7);
            Click(window.LapButton);
            Require(window.LastLap.Text.Contains("00:07.00"), "Kronometre turu");
            Click(window.TimerToggle);
            window.ApplyPalette(ColorMode.Light);
            Require(((SolidColorBrush)window.Shell.Background).Color.R > 220, "Açık tema renkleri");
            var timerArtwork = new RenderTargetBitmap((int)Math.Ceiling(window.ActualWidth),
                (int)Math.Ceiling(window.ActualHeight), 96, 96, PixelFormats.Pbgra32);
            await Task.Delay(80);
            timerArtwork.Render(window.Shell);
            var timerEncoder = new PngBitmapEncoder();
            timerEncoder.Frames.Add(BitmapFrame.Create(timerArtwork));
            using (var file = File.Create(Path.Combine(folder, "kiyan-zaman.png"))) timerEncoder.Save(file);
            Click(window.AudioTab);
            Require(window.AudioLevel.Text == "%54", "Ses paneli açıldı");
            window.AudioSlider.Value = 71;
            window.CommitVolume();
            Require(demoAudio.Read().Percent == 71, "Ses kaydırıcısı");
            window.AdjustVolume(2);
            Require(demoAudio.Read().Percent == 73, "Ses kademesi");
            window.AdjustVolume(100);
            Require(demoAudio.Read().Percent == 100, "Ses üst sınırı");
            Click(window.Mute);
            Require(demoAudio.Read().Muted && Equals(window.Mute.Content, "Sesi aç"), "Sessize alma");
            Click(window.Mute);
            Require(!demoAudio.Read().Muted, "Sesi açma");
            await Task.Delay(80);
            timerArtwork = new RenderTargetBitmap((int)Math.Ceiling(window.ActualWidth),
                (int)Math.Ceiling(window.ActualHeight), 96, 96, PixelFormats.Pbgra32);
            timerArtwork.Render(window.Shell);
            var audioEncoder = new PngBitmapEncoder();
            audioEncoder.Frames.Add(BitmapFrame.Create(timerArtwork));
            using (var file = File.Create(Path.Combine(folder, "kiyan-ses.png"))) audioEncoder.Save(file);
            Click(window.Header);
            await Task.Delay(320);
            Require(window.ActualWidth < 245 && !window.Panel.IsVisible, "Kapsül animasyonla kapandı");
            results.Add($"GEÇTİ: Açma/kapama, ileri/geri, oynat/duraklat, sarma, kaynak değiştirme, geri sayım, tur kaydı, açık tema, kenar konumları, ses seviyesi, sessize alma ve tam ekran sınır hesapları ({clock.ElapsedMilliseconds} ms).");
        }
        catch (Exception error) { exit = 1; results.Add("BAŞARISIZ: " + error); }
        finally { window?.Close(); File.WriteAllLines(Path.Combine(folder, "test-sonucu.txt"), results); }
        return exit;
    }

    private static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    private static void Require(bool valid, string step)
    {
        if (!valid) throw new InvalidOperationException(step);
    }
}
