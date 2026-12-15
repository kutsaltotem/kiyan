using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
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
            foreach (ColorMode mode in new[] { ColorMode.Dark, ColorMode.Light })
                foreach (var accent in Enum.GetValues<AccentChoice>())
                {
                    Color[] candidates = (accent is AccentChoice.Windows or AccentChoice.Artwork)
                        ? [Colors.White, Colors.Black, Colors.Red, Colors.Yellow, Colors.Navy] : [Colors.Transparent];
                    foreach (var candidate in candidates)
                    {
                        var palette = OverlayPalette.Create(mode, accent, false, systemAccent: candidate,
                            artworkAccent: accent == AccentChoice.Artwork ? candidate : null);
                        Require(OverlayPalette.Contrast(palette.Ink, palette.Surface) >= 4.5 &&
                            OverlayPalette.Contrast(palette.MutedInk, palette.Surface) >= 4.5 &&
                            OverlayPalette.Contrast(palette.Accent, palette.Surface) >= 4.5 &&
                            OverlayPalette.Contrast(palette.Accent, palette.AccentInk) >= 4.5 &&
                            OverlayPalette.Contrast(palette.Accent, palette.ControlFill) >= 4.5,
                            $"Tema kontrastı ({mode}, {accent}, {candidate})");
                    }
                }
            Require(OverlayPalette.Create(ColorMode.Windows, AccentChoice.Mint, false, Colors.White).Surface ==
                OverlayPalette.Create(ColorMode.Light, AccentChoice.Mint, false).Surface &&
                OverlayPalette.Create(ColorMode.Windows, AccentChoice.Mint, false, Colors.Black).Surface ==
                OverlayPalette.Create(ColorMode.Dark, AccentChoice.Mint, false).Surface, "Windows temasını izleme");
            foreach (ColorMode mode in new[] { ColorMode.Dark, ColorMode.Light })
                Require(OverlayPalette.Create(mode, AccentChoice.Artwork, false).Accent == OverlayPalette.Create(mode, AccentChoice.Mint, false).Accent,
                    $"Kapaksız albüm vurgusu Nane'ye düşer ({mode})");
            Require(OverlayPalette.Create(ColorMode.Dark, AccentChoice.Artwork, true, artworkAccent: Colors.Red).Accent == SystemColors.HighlightColor,
                "Yüksek kontrastta albüm vurgusu sistem rengidir");
            // Pano kayıt etiketi (Seek, 9.5 pt) kayıt zemininde ve yüzeyde; Rafı temizle simgesi kendi zemininde okunur kalmalı.
            foreach (ColorMode mode in new[] { ColorMode.Dark, ColorMode.Light })
                foreach (var surface in Enum.GetValues<SurfaceStyle>())
                {
                    var palette = OverlayPalette.Create(mode, AccentChoice.Mint, false, surface: surface);
                    Require(OverlayPalette.Contrast(palette.Seek, palette.ControlFill) >= 4.5 &&
                        OverlayPalette.Contrast(palette.Seek, palette.Surface) >= 4.5 &&
                        OverlayPalette.Contrast(palette.Danger, palette.DangerFill) >= 4.5,
                        $"Küçük etiket ve tehlike rengi kontrastı ({mode}, {surface})");
                }
            var contrastPalette = OverlayPalette.Create(ColorMode.Light, AccentChoice.Rose, true);
            Require(contrastPalette.SeekTrack == SystemColors.GrayTextColor && contrastPalette.Danger == SystemColors.WindowTextColor &&
                contrastPalette.DangerFill == SystemColors.WindowColor, "Yüksek kontrastta iz ve tehlike renkleri sistemden gelir");
            // Ekolayzer çubukları: koyu temada eski mavi→nane gradyanı aynen kalır; açık temada iki uç da zeminde ≥3:1;
            // yüksek kontrastta sistem vurgu rengidir.
            var darkEq = OverlayPalette.Create(ColorMode.Dark, AccentChoice.Violet, false);
            Require(darkEq.EqLow == Color.FromRgb(0x2F, 0x8C, 0xFF) && darkEq.EqHigh == Color.FromRgb(0x6F, 0xDD, 0xC0),
                "Koyu temada ekolayzer gradyanı değişmez");
            foreach (var accent in Enum.GetValues<AccentChoice>())
            {
                var lightEq = OverlayPalette.Create(ColorMode.Light, accent, false, systemAccent: Colors.Yellow, artworkAccent: Colors.Yellow);
                Require(OverlayPalette.Contrast(lightEq.EqLow, lightEq.Surface) >= 3 && OverlayPalette.Contrast(lightEq.EqHigh, lightEq.Surface) >= 3,
                    $"Açık temada ekolayzer çubukları görünür ({accent})");
            }
            Require(contrastPalette.EqLow == SystemColors.HighlightColor && contrastPalette.EqHigh == SystemColors.HighlightColor,
                "Yüksek kontrastta ekolayzer sistem vurgu rengidir");
            byte[] Pixels(byte b, byte g, byte r)
            {
                var data = new byte[12 * 12 * 4];
                for (int i = 0; i < data.Length; i += 4) { data[i] = b; data[i + 1] = g; data[i + 2] = r; data[i + 3] = 255; }
                return data;
            }
            Require(ArtworkAccent.Pick(Pixels(128, 128, 128)) is null && ArtworkAccent.Pick(Pixels(8, 8, 8)) is null
                && ArtworkAccent.Pick(Pixels(20, 30, 220)) is { R: > 200, G: < 60, B: < 60 }, "Kapak tonu seçimi: gri ve karanlıkta varsayılan");
            var song = new MediaIdentity("Spotify", "Kıyı", "Ada", "Deniz");
            Require(MediaIdentity.Step(null, song, true, false) == ArtworkStep.Clear
                && MediaIdentity.Step(song, song, true, true) == ArtworkStep.Keep
                && MediaIdentity.Step(song, song, false, true) == ArtworkStep.Clear
                && MediaIdentity.Step(song with { Artist = "" }, song, true, true) == ArtworkStep.Keep
                && MediaIdentity.Step(song with { Title = "" }, song, true, true) == ArtworkStep.Keep
                && MediaIdentity.Step(song with { Album = "" }, song, true, true) == ArtworkStep.Keep
                && MediaIdentity.Step(song, song with { Album = "Deniz (Deluxe)" }, true, true) == ArtworkStep.KeepAndReload
                && MediaIdentity.Step(song, song with { Title = "Cam" }, true, true) == ArtworkStep.KeepSameAlbum
                && MediaIdentity.Step(song, song with { Title = "Cam" }, true, false) == ArtworkStep.Clear
                && MediaIdentity.Step(song, song with { Title = "Cam", Album = "Başka" }, true, true) == ArtworkStep.Clear
                && MediaIdentity.Step(song, song with { Title = "Cam", Album = "" }, true, true) == ArtworkStep.Clear
                && MediaIdentity.Step(song, song with { Artist = "Başka" }, true, true) == ArtworkStep.Clear
                && MediaIdentity.Step(song, song with { App = "Chrome" }, true, true) == ArtworkStep.Clear,
                "Kapak: parça değişimi, aynı albüm ve metadata yenilemesi ayrılır");
            Require(new PlaybackClock(10, 1000, 2).At(2500) == 13 && new PlaybackClock(10, 1000, .5).At(2500) == 10.75
                && new PlaybackClock(10, 1000, -1).At(2500) == 8.5 && new PlaybackClock(10, 1000, 1).At(900) == 10
                && PlaybackClock.EffectiveRate(false, 2) == 0 && PlaybackClock.EffectiveRate(true, double.NaN) == 1
                && PlaybackClock.EffectiveRate(true, null) == 1, "Oynatma hızı sözleri ve süre tahminini birlikte ilerletir");
            var shownSong = new Track("Kıyı", "Ada", Sources: 1, App: "Spotify");
            Require(!TrackChange.IsNewTrack(null, shownSong) && !TrackChange.IsNewTrack(shownSong, shownSong with { Playing = true, Position = 9 })
                && !TrackChange.IsNewTrack(shownSong with { Detail = TrackChange.NoArtistDetail }, shownSong)
                && !TrackChange.IsNewTrack(shownSong with { Title = TrackChange.UntitledTitle }, shownSong)
                && !TrackChange.IsNewTrack(shownSong, shownSong with { Sources = 0 })
                && TrackChange.IsNewTrack(shownSong, shownSong with { Title = "Cam" })
                && TrackChange.IsNewTrack(shownSong, shownSong with { Detail = "Başka" })
                && TrackChange.IsNewTrack(shownSong, shownSong with { App = "Radyo" }),
                "Geç gelen sanatçı/başlık parça geçişini yeniden oynatmaz");
            Require(!TrackChange.ShouldNotify(null, shownSong)
                && !TrackChange.ShouldNotify(shownSong with { Detail = TrackChange.NoArtistDetail }, shownSong)
                && TrackChange.ShouldNotify(shownSong with { Sources = 0 }, shownSong),
                "Gecikmiş metadata paneli açmaz, yeni oturum açabilir");
            var windowsTheme = new Windows.UI.ViewManagement.UISettings();
            var systemAccent = windowsTheme.GetColorValue(Windows.UI.ViewManagement.UIColorType.Accent);
            Require(systemAccent.A > 0, "Windows vurgu rengi salt okunur erişilebilir");
            const int left = 2560, right = 4480, bottom = 1080;
            Require(Native.Covers(left, 0, right, bottom, left, 0, right, bottom), "İkinci ekranda tam ekran");
            Require(!Native.Covers(left, 0, right, bottom, 0, 0, 2560, 1440), "Ana ekran ikinci ekrana karışmaz");
            Require(!Native.Covers(left, 0, right, bottom, left, 0, right, 1032), "Çalışma alanı tam ekran sayılmaz");
            var panelDdc = new ExternalMonitor(1, "Panel", "D2", 10, 60, 110, (IntPtr)42, 0, 7);
            Require(panelDdc.Percent == 50 && panelDdc.Matches((IntPtr)42, "D2", 0, "Panel", 7)
                && !panelDdc.Matches((IntPtr)41, "D1", 0, "Panel", 7)
                && !panelDdc.Matches((IntPtr)42, "D2", 1, "Panel", 7)
                && !panelDdc.Matches((IntPtr)42, "D2", 0, "Panel", 8),
                "DDC hedefi ekran sırasına göre başka panele kaymaz");
            long catalogTime = 0;
            int displayGeneration = 1, monitorReads = 0;
            var slowList = new TaskCompletionSource<IReadOnlyList<ExternalMonitor>>();
            var catalog = new MonitorCatalog(() =>
            {
                monitorReads++;
                return monitorReads == 1 ? slowList.Task : Task.FromResult<IReadOnlyList<ExternalMonitor>>([]);
            }, () => displayGeneration, () => catalogTime);
            var firstList = catalog.GetAsync();
            Require(!firstList.IsCompleted && catalog.GetAsync() == firstList && monitorReads == 1,
                "İki görünüm tek arka plan okuması paylaşır");
            displayGeneration++;
            var secondList = catalog.GetAsync();
            slowList.SetResult([panelDdc]);
            await firstList;
            Require(!catalog.IsCurrent(firstList) && catalog.IsCurrent(secondList) && monitorReads == 2,
                "Yeni ekran listesi önceki geç yanıttan korunur");
            catalogTime = 29999;
            await catalog.GetAsync();
            Require(monitorReads == 2, "Monitör önbelleği korunur");
            catalogTime++;
            await catalog.GetAsync();
            catalog.Forget();
            await catalog.GetAsync();
            Require(monitorReads == 4, "Süre dolunca ve yazma sonrası monitörler yeniden okunur");
            var workLeft = new System.Drawing.Rectangle(-1920, -104, 1920, 1032);
            Require(Native.Adjacent(workLeft, new(-120, 882, 120, 46), DockEdge.Bottom, 390, 255, 12) == new System.Drawing.Point(-390, 615)
                && Native.Adjacent(workLeft, new(-1920, -104, 120, 46), DockEdge.Top, 260, 170, 8) == new System.Drawing.Point(-1920, -50)
                && Native.Adjacent(workLeft, new(-52, 850, 52, 78), DockEdge.Right, 260, 170, 8) == new System.Drawing.Point(-320, 758)
                && Native.Adjacent(workLeft, new(-1920, -104, 52, 78), DockEdge.Left, 260, 170, 8) == new System.Drawing.Point(-1860, -104),
                "Ayna ve önizleme dört kenarda negatif koordinatlı çalışma alanında kalır");
            Require(Native.Anchor(2560, 0, 4480, 1032, 404, 255, 8, DockEdge.Right) == (4068, 388), "Sağ ekran sabitleme");
            Require(Native.Anchor(2560, 0, 4480, 1032, 52, 46, 8, DockEdge.Left) == (2568, 493), "Sol ekran sabitleme");
            Require(Native.Anchor(0, 36, 2560, 1440, 236, 42, 0, DockEdge.Top) == (1162, 36),
                "Çentik ayrılmış çalışma alanına taşmaz");
            Require(Native.Anchor(-1920, -104, 0, 928, 44, 96, 8, DockEdge.Left) == (-1912, 364)
                && Native.Anchor(-1920, -104, 0, 928, 44, 96, 8, DockEdge.Right) == (-52, 364),
                "Dikey tutamak iki yanda ortalanır");
            Require(Native.Anchor(2560, 0, 4480, 1032, 236, 46, 8, DockEdge.Bottom, 100) == (4236, 978)
                && Native.Anchor(2560, 0, 4480, 1032, 236, 46, 8, DockEdge.Top, -100) == (2568, 8),
                "Üst ve alt yatay konum çalışma alanında kalır");
            Require(Native.Anchor(-1920, -104, 0, 928, 404, 255, 8, DockEdge.Bottom, 100) == (-412, 665),
                "Sol monitörde geniş alt panelin hizası");
            var bounds = new System.Drawing.Rectangle(-1920, -100, 1920, 1080);
            var work = new System.Drawing.Rectangle(-1920, -100, 1920, 1032);
            var protectedBottom = CapsuleWindow.ReserveAutoHideArea(bounds, bounds, 48);
            Require(protectedBottom == work && CapsuleWindow.ReserveAutoHideArea(work, bounds, 48) == work,
                "Otomatik gizlenen alt çubuk için alan ayrılır, mevcut alan iki kez kısalmaz");
            Require(EdgeHover.InZone(bounds, bounds, new(-125, 979), DockEdge.Bottom, 1, offset: 100) &&
                !EdgeHover.InZone(bounds, protectedBottom, new(-125, 979), DockEdge.Bottom, 1, offset: 100) &&
                !EdgeHover.InZone(bounds, bounds, new(-960, 979), DockEdge.Bottom, 1, offset: 100),
                "Alt kenar algılama yatay konumu izler ve korunan çubuğa taşmaz");
            Require(EdgeHover.InZone(bounds, work, new(-960, -95), DockEdge.Top, 1.5), "150% DPI üst kenar");
            Require(!EdgeHover.InZone(bounds, work, new(-960, -94), DockEdge.Top, 1.5), "Üst kenar derinliği sınırlı");
            Require(!EdgeHover.InZone(bounds, work, new(-1920, -100), DockEdge.Top, 1), "Köşe tetiklemez");
            Require(EdgeHover.InZone(bounds, work, new(-1917, 416), DockEdge.Left, 1), "Negatif koordinatlı sol kenar");
            Require(EdgeHover.InZone(bounds, work, new(-1, 416), DockEdge.Right, 1), "Negatif koordinatlı sağ kenar");
            Require(!EdgeHover.InZone(bounds, work, new(0, 416), DockEdge.Right, 1), "Komşu ekran tetiklemez");
            Require(!EdgeHover.InZone(bounds, new(-1880, -100, 1880, 1032), new(-1920, 416), DockEdge.Left, 1),
                "Görev çubuğuna ayrılmış kenar tetiklemez");
            var hoverTiming = new EdgeHover();
            Require(hoverTiming.Update(0, true, false, EdgeResponse.Fast) is null &&
                hoverTiming.Update(119, true, false, EdgeResponse.Fast) is null &&
                hoverTiming.Update(120, true, false, EdgeResponse.Fast) == true &&
                hoverTiming.Update(130, false, false, EdgeResponse.Fast) is null &&
                hoverTiming.Update(389, false, false, EdgeResponse.Fast) is null &&
                hoverTiming.Update(390, false, false, EdgeResponse.Fast) == false, "Hızlı kenar açma ve kapama süreleri");
            Require(hoverTiming.Update(500, true, false, EdgeResponse.Deliberate) is null &&
                hoverTiming.Update(899, true, false, EdgeResponse.Deliberate) is null &&
                hoverTiming.Update(900, true, false, EdgeResponse.Deliberate) == true &&
                hoverTiming.Update(910, false, false, EdgeResponse.Deliberate) is null &&
                hoverTiming.Update(1709, false, false, EdgeResponse.Deliberate) is null &&
                hoverTiming.Update(1710, false, false, EdgeResponse.Deliberate) == false, "Yavaş kenar açma ve kapama süreleri");
            var shake = new MouseShake();
            Require(!shake.Sample(new(0, 0), 0, ShakeSensitivity.Normal)
                && !shake.Sample(new(80, 1), 70, ShakeSensitivity.Normal)
                && !shake.Sample(new(0, 0), 140, ShakeSensitivity.Normal)
                && !shake.Sample(new(81, 2), 210, ShakeSensitivity.Normal)
                && shake.Sample(new(0, 0), 280, ShakeSensitivity.Normal), "Dört yatay vuruşta sallama");
            Require(!shake.Sample(new(80, 0), 310, ShakeSensitivity.Normal), "Sallama bekleme süresi");
            Require(!Gesture(ShakeSensitivity.Off, 150, 0, 70), "Sallama varsayılan kapalı");
            Require(!Gesture(ShakeSensitivity.Normal, 38, 0, 70), "Küçük hareket tetiklemez");
            Require(!Gesture(ShakeSensitivity.Normal, 80, 60, 70), "Çapraz hareket tetiklemez");
            Require(!Gesture(ShakeSensitivity.Normal, 80, 0, 320), "Yavaş hareket tetiklemez");
            Require(!Gesture(ShakeSensitivity.Low, 80, 0, 70)
                && Gesture(ShakeSensitivity.High, 60, 0, 70), "Sallama hassasiyet profilleri");
            var followed = CapsuleWindow.FollowDisplay(true, false, "A", "B");
            Require(followed == "B" && CapsuleWindow.FollowDisplay(true, true, followed, "A") == "B"
                && CapsuleWindow.FollowDisplay(true, false, followed, "A") == "A"
                && CapsuleWindow.FollowDisplay(false, true, followed, "A") is null,
                "İmleci izleyen panel açıldığı ekranda kalır, kapanınca izlemeye döner");
            foreach (var screen in Screen.AllScreens)
            {
                var monitorBounds = screen.Bounds;
                Require(Native.Covers(monitorBounds.Left, monitorBounds.Top, monitorBounds.Right, monitorBounds.Bottom,
                    monitorBounds.Left + 2, monitorBounds.Top, monitorBounds.Right, monitorBounds.Bottom - 2), "Tam ekran piksel toleransı");
                foreach (var other in Screen.AllScreens.Where(s => !s.Bounds.IntersectsWith(monitorBounds)))
                    Require(!Native.Covers(monitorBounds.Left, monitorBounds.Top, monitorBounds.Right, monitorBounds.Bottom, other.Bounds.Left,
                        other.Bounds.Top, other.Bounds.Right, other.Bounds.Bottom), "Diğer ekrandaki oyun bu ekranı gizlemez");
                results.Add($"Ekran: {screen.DeviceName} {screen.Bounds.Width}x{screen.Bounds.Height}, ana={screen.Primary}");
                Require(Native.BottomAutoHideHeight(screen.Bounds, 48) >= 0, "Alt appbar sorgusu salt okunur çalıştı");
            }

            var delayedRead = new TaskCompletionSource<MemoryStream>();
            bool cancelRequested = false;
            try
            {
                await MediaRequest.RunAsync(token =>
                {
                    token.Register(() => cancelRequested = true);
                    return delayedRead.Task;
                }, TimeSpan.Zero);
                throw new InvalidOperationException("Geciken medya isteği zaman aşımına uğramadı");
            }
            catch (TimeoutException) { }
            Require(cancelRequested && await MediaRequest.RunAsync(_ => Task.FromResult(42), TimeSpan.Zero) == 42,
                "Medya isteği iptal edilince sonraki okuma beklemez");
            using var lateCover = new MemoryStream();
            delayedRead.SetResult(lateCover);
            await Task.Yield();
            Require(!lateCover.CanRead, "Geç kalan medya akışı kapatılır");
            using var stopped = new System.Threading.CancellationTokenSource();
            var mirrorBuffer = new MirrorBuffer();
            Require(mirrorBuffer.TryBegin() && !mirrorBuffer.TryBegin(), "Ekrana aktarılırken ikinci kamera karesi bekletilmez");
            var firstFrame = mirrorBuffer.GetPixels(320, 240);
            mirrorBuffer.End();
            Require(mirrorBuffer.TryBegin() && ReferenceEquals(firstFrame, mirrorBuffer.GetPixels(320, 240))
                && mirrorBuffer.GetPixels(640, 480).Length == 640 * 480 * 4, "Ayna arabelleği yalnız çözünürlük değişince yenilenir");
            mirrorBuffer.End();
            mirrorBuffer.Clear();
            var delayedCamera = new TaskCompletionSource<MemoryStream>();
            bool cameraCancelled = false;
            var pendingCamera = MediaRequest.RunAsync(token =>
            {
                token.Register(() => cameraCancelled = true);
                return delayedCamera.Task;
            }, TimeSpan.FromSeconds(10), stopped.Token);
            stopped.Cancel();
            try { await pendingCamera; Require(false, "Kapanış başlatmayı durdurur"); }
            catch (OperationCanceledException) { }
            using var lateCamera = new MemoryStream();
            delayedCamera.SetResult(lateCamera);
            await Task.Yield();
            Require(cameraCancelled && !lateCamera.CanRead, "Kapanıştan sonra gelen kamera kaynağı bırakılır");
            int attempts = 0;
            var command = new TaskCompletionSource<bool>();
            try
            {
                await MediaRequest.RunAsync(token =>
                {
                    attempts++;
                    token.Register(() => command.TrySetCanceled(token));
                    return command.Task;
                }, TimeSpan.Zero);
                throw new InvalidOperationException("Yanıtsız komut beklemeyi bırakmadı");
            }
            catch (TimeoutException) { }
            Require(command.Task.IsCanceled && attempts == 1, "Yanıtsız komut tek kez gönderilir ve iptal edilir");
            Require(await MediaRequest.RunAsync(_ => Task.FromResult(true), TimeSpan.Zero), "Sonraki komut çalışır");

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
            if (MediaSourceApp.UseInstalledSource("Microsoft.WindowsCalculator_8wekyb3d8bbwe!App", open: false))
                results.Add("Windows uygulama listesinde AUMID eşleştirmesi salt okunur doğrulandı.");
            else results.Add("Windows uygulama listesinde test için seçilen Hesap Makinesi kaydı bulunamadı.");
            Require(!MediaSourceApp.UseInstalledSource("Kiyan.TestFixture.DoesNotExist", open: false), "Kayıtsız medya kaynağı eşleşmedi");
            using (var realPeak = new WindowsAudioPeak())
            {
                bool connected = false, signal = false;
                for (int i = 0; i < 5; i++)
                {
                    double? value = realPeak.Read();
                    if (value is { } peak)
                    {
                        Require(peak is >= 0 and <= 1, "Core Audio sinyal aralığı");
                        connected = true;
                        signal |= peak > 0;
                    }
                    if (signal) break;
                    await Task.Delay(65);
                }
                results.Add(connected ? signal
                    ? "Windows Core Audio sinyal ölçeri salt okunur doğrulandı, mevcut çıkışta sinyal gözlendi."
                    : "Windows Core Audio sinyal ölçeri salt okunur doğrulandı, örneklemede çıkış sessizdi."
                    : "Windows Core Audio sinyal ölçeri bu oturumda bağlanamadı.");
            }
            var clock = Stopwatch.StartNew();
            TimeSpan elapsed = TimeSpan.Zero;
            var demoAudio = new DemoAudio();
            var demoMedia = new DemoMedia();
            var demoPeak = new DemoAudioPeak();
            var demoClipboard = new DemoClipboard();
            string fixtures = Directory.CreateDirectory(Path.Combine(folder, "test-verisi-" + Guid.NewGuid().ToString("N"))).FullName;
            var shelfFile = Path.Combine(fixtures, "pano.dat");
            var demoShelf = new ClipboardShelf(shelfFile);
            string sampleFolder = Directory.CreateDirectory(Path.Combine(fixtures, "Örnek klasör")).FullName;
            string sampleApp = Path.Combine(fixtures, "Örnek uygulama.exe");
            File.WriteAllBytes(sampleApp, []);
            string? selection = null;
            string? launched = null;
            bool motion = true;
            var clockTime = new DateTimeOffset(2026, 12, 7, 19, 42, 0, TimeSpan.FromHours(3));
            string? fullscreenDisplay = null;
            window = new CapsuleWindow(demoMedia, test: true, new TimerState(() => elapsed), demoAudio,
                _ => selection, path => launched = path, demoClipboard, demoShelf, () => motion, demoPeak, () => clockTime, screen => screen.DeviceName == fullscreenDisplay);
            window.Show();
            await window.RefreshAsync();
            await Task.Delay(80);
            Require(window.TrackTitle.Text == "Kıyı Işıkları", "Sentetik ilk parça");
            IntPtr handle = new WindowInteropHelper(window).Handle;
            window.RequestKeyboardMode(Native.Foreground);
            Require(Native.IsPassive(handle) && Native.Foreground != handle, "Test penceresi odağı almadı");
            var headerPeer = new ButtonAutomationPeer(window.Header);
            Require(headerPeer.GetName() == "Kiyan panelini aç veya kapat" && headerPeer.IsKeyboardFocusable(),
                "Kapsülün erişilebilir adı ve klavye denetimi");
            ((IInvokeProvider)headerPeer.GetPattern(PatternInterface.Invoke)).Invoke();
            await Task.Delay(320);
            for (int wait = 0; wait < 20 && !(window.ActualWidth > window.ExpectedExpandedWidth - 15 && window.Panel.IsVisible); wait++) await Task.Delay(100);
            Require(window.ActualWidth > window.ExpectedExpandedWidth - 15 && window.Panel.IsVisible, "Kapsül animasyonla açıldı");
            Require(AutomationProperties.GetItemStatus(window.Header) == "Genişletildi", "Kapsülün açık durumu");
            Require(window.TrackTitle.FontSize >= 16 && window.TrackDetail.FontSize >= 12 &&
                window.ToolsPlate.ActualHeight >= 32 && window.Play.Padding.Left == 13,
                "Geniş panelde tipografi ve denetim aralıkları korunur");
            Require(OverlayPalette.Contrast(((SolidColorBrush)window.MediaTab.Background).Color,
                ((SolidColorBrush)window.MediaTab.Foreground).Color) >= 4.5, "Seçili sekmenin metin kontrastı");
            string originalTime = window.TimeTotal.Text;
            window.TimeTotal.Text = "-12:34:56";
            window.UpdateLayout();
            Require(window.TimeTotal.ActualWidth > 38 && window.Timeline.ActualWidth > 100,
                "Uzun süre etiketi çizgiyi taşırmadan genişler");
            window.TimeTotal.Text = originalTime;
            window.UpdateLayout();
            Require(window.PeakMeter.IsVisible && window.PeakMeter.Value == 62, "Sentetik sinyal göstergesi");
            Require(window.PeakMeter.Template.FindName("PART_Indicator", window.PeakMeter) is Border { ActualWidth: > 5 },
                "Sinyal çubuğu ekranda doldu");
            demoPeak.Value = 0;
            window.RefreshPeak();
            Require(window.PeakMeter.Value == 0 && window.PeakMeter.IsVisible, "Sessiz çıkış sıfır gösterir");
            demoPeak.Value = null;
            window.RefreshPeak();
            Require(!window.PeakMeter.IsVisible && window.PeakLabel.Text == "Çıkış algılanmadı", "Eksik aygıt ayrıca gösterilir");
            demoPeak.Value = .62;
            window.RefreshPeak();
            int eqListeners = EqClock.Listeners;
            Require(!SystemParameters.ClientAreaAnimation || eqListeners > 0 && EqClock.Running, "Ses çubukları ortak saatle oynar");
            Wheel(window.TabStrip, -120);
            Require(window.TimerPane.IsVisible, "Tekerlek sonraki sekmeye geçti");
            Require(!SystemParameters.ClientAreaAnimation || EqClock.Listeners == eqListeners - 1 && EqClock.Running == (EqClock.Listeners > 0),
                "Görünmeyen ses çubuğu ortak saatten ayrılır");
            Require(window.PeakMeter.Value == 0, "Medya sekmesi dışındayken gösterge durur");
            Wheel(window.TabStrip, 120);
            Require(window.MediaPane.IsVisible, "Tekerlek önceki sekmeye geçti");
            Wheel(window.TabStrip, 120);
            Require(window.ShortcutsPane.IsVisible, "Tekerlek sekme başında sarıyor");
            Wheel(window.TabStrip, -120);
            Require(window.MediaPane.IsVisible, "Tekerlek sekme sonunda sarıyor");
            Point inPanel = window.Panel.PointToScreen(new Point(70, 25));
            Point outsidePanel = window.Panel.PointToScreen(new Point(-10, -10));
            Require(!HorizontalWheel(handle, 120, 1, outsidePanel) && window.MediaPane.IsVisible,
                "Panel dışındaki yatay kaydırma işlenmez");
            Require(!HorizontalWheel(IntPtr.Zero, 120, 2, inPanel) && window.MediaPane.IsVisible,
                "Başka pencereye ait yatay kaydırma işlenmez");
            Require(HorizontalWheel(handle, 40, 10, inPanel) && window.MediaPane.IsVisible,
                "Küçük yatay kaydırma henüz sekme değiştirmez");
            Require(HorizontalWheel(handle, 80, 50, inPanel) && window.TimerPane.IsVisible,
                "Yatay kaydırmanın toplamı sağdaki sekmeye geçirir");
            Require(HorizontalWheel(handle, 120, 60, inPanel) && window.TimerPane.IsVisible,
                "Yatay kaydırmanın ataleti sekmeyi yeniden değiştirmez");
            Require(HorizontalWheel(handle, 120, 300, inPanel) && window.ClipboardPane.IsVisible,
                "Yeni yatay hareket sonraki sekmeye geçirir");
            Require(HorizontalWheel(handle, -120, 550, inPanel) && window.TimerPane.IsVisible,
                "Negatif yatay kaydırma sola geçirir");
            Require(HorizontalWheel(handle, -120, 800, inPanel) && window.MediaPane.IsVisible,
                "Yatay kaydırma önceki sekmeye döner");
            Require(Native.Foreground != handle, "Yatay kaydırma odak almadı");
            results.Add("Yatay kaydırma: Pencere iletisi, negatif ekran koordinatları, iki yön, kısmi delta, atalet ve odak geçti. Fiziksel dokunmatik yüzey kullanılmadı.");
            Click(window.Next);
            Require(window.TrackTitle.Text == "Cam Dalga", "İleri düğmesi");
            Click(window.Previous);
            Require(window.TrackTitle.Text == "Kıyı Işıkları", "Geri düğmesi");
            Click(window.Play);
            Require(Equals(window.Play.Content, "Oynat"), "Duraklat düğmesi");
            Click(window.Play);
            Require(Equals(window.Play.Content, "Duraklat"), "Oynat düğmesi");
            Require(window.Timeline.IsEnabled && window.Timeline.Maximum == 185, "Zaman çizgisi");
            window.Timeline.BeginAdjustment(Key.PageUp, ModifierKeys.None);
            window.Timeline.Value = 75;
            await window.RefreshAsync();
            Require(window.Timeline.Value == 75 && (await demoMedia.ReadAsync()).Position != 75,
                "Tuş basılıyken medya yenilemesi sarma hedefini silmez");
            window.Timeline.EndAdjustment(Key.PageUp);
            Require((await demoMedia.ReadAsync()).Position == 75 && !window.Timeline.IsAdjusting,
                "Page Up bırakıldığında oynatıcı sarılır");
            var seekPeer = UIElementAutomationPeer.CreatePeerForElement(window.Timeline);
            Require(seekPeer.GetName() == "Parça konumu", "Zaman çizgisinin erişilebilir adı");
            ((IRangeValueProvider)seekPeer.GetPattern(PatternInterface.RangeValue)).SetValue(95);
            Require(window.TimeCurrent.Text == "1:35" && window.TimeTotal.Text == "-1:30", "Sarma komutu");
            window.UpdateLayout();
            window.PreviewSeekAt(new Point(window.Timeline.ActualWidth / 2, 10));
            Require(window.Timeline.ToolTip is string midpoint && midpoint.StartsWith("1:32 · ")
                && window.Timeline.Value == 95 && (await demoMedia.ReadAsync()).Position == 95,
                "Zaman çizgisi önizlemesi oynatıcıyı sarmadan hedef süreyi gösterir");
            window.PreviewSeekAt(new Point(-10, 10));
            Require(window.Timeline.ToolTip is string startTip && startTip.StartsWith("0:00 · "), "Önizleme başlangıçla sınırlıdır");
            window.UpdateLayout();
            CaptureTheme("kiyan-kalan-sure.png");
            Click(window.TimeMode);
            window.UpdateLayout();
            Require(window.TimeTotal.Text == "3:05" && AutomationProperties.GetHelpText(window.TimeMode) == "Kalan süreyi göster",
                "Toplam süre ve erişilebilir mod açıklaması");
            CaptureTheme("kiyan-toplam-sure.png");
            await window.RefreshAsync();
            Require(window.TimeTotal.Text == "3:05" && window.Timeline.Value == 95, "Yenilemede süre seçimi ve konum korunur");
            Click(window.TimeMode);
            Require(window.TimeTotal.Text == "-1:30", "Kalan süreye dönüş");
            Click(window.Source);
            Require(window.TrackTitle.Text == "Akşam Sinyali", "Kaynak değişimi");
            var radioModes = new ContextMenu();
            window.AddPlaybackModes(radioModes);
            Require(radioModes.Items.Count == 0, "Desteklenmeyen karıştırma ve tekrar seçenekleri gizlenir");
            Click(window.OpenPlayer);
            Require(demoMedia.LastOpenedSource == "Akşam Sinyali", "Kapak seçili oynatıcıya gider");
            ((IRangeValueProvider)seekPeer.GetPattern(PatternInterface.RangeValue)).SetValue(45);
            Click(window.Stop);
            Require(Equals(window.Play.Content, "Oynat") && window.TimeCurrent.Text == "0:00", "Durdur düğmesi");
            Click(window.Play);
            Click(window.Source);
            Require(window.TrackTitle.Text == "Kıyı Işıkları", "Kaynak sırası");
            var playbackModes = new ContextMenu();
            window.AddPlaybackModes(playbackModes);
            var speeds = FindOption(playbackModes.Items, "Oynatma hızı");
            Require(FindOption(speeds.Items, "1×").IsChecked, "Oynatıcı başlangıç hızı");
            FindOption(speeds.Items, $"{1.5:0.##}×").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Require((await demoMedia.ReadAsync()).PlaybackRate == 1.5, "Hız seçimi oynatıcıya gider");
            FindOption(playbackModes.Items, "Karışık çal").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            FindOption(FindOption(playbackModes.Items, "Tekrar").Items, "Parçayı tekrarla").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Require(await demoMedia.ReadAsync() is { Shuffle: true, Repeat: Windows.Media.MediaPlaybackAutoRepeatMode.Track },
                "Oynatıcı karışık çalma ve parça tekrarını alır");
            var confirmedModes = new ContextMenu();
            window.AddPlaybackModes(confirmedModes);
            var confirmedSpeeds = FindOption(confirmedModes.Items, "Oynatma hızı");
            Require(FindOption(confirmedSpeeds.Items, $"{1.5:0.##}×").IsChecked, "Onaylanan hız işaretlenir");
            FindOption(confirmedSpeeds.Items, "1×").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Require(FindOption(confirmedModes.Items, "Karışık çal").IsChecked
                && FindOption(FindOption(confirmedModes.Items, "Tekrar").Items, "Parçayı tekrarla").IsChecked,
                "Yeniden açılan menü oynatıcının durumunu gösterir");
            FindOption(confirmedModes.Items, "Karışık çal").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            FindOption(FindOption(confirmedModes.Items, "Tekrar").Items, "Kapalı").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            var artwork = new RenderTargetBitmap((int)Math.Ceiling(window.ActualWidth), (int)Math.Ceiling(window.ActualHeight),
                96, 96, PixelFormats.Pbgra32);
            artwork.Render(window.Shell);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(artwork));
            using (var file = File.Create(Path.Combine(folder, "kiyan-demo.png"))) encoder.Save(file);
            window.ApplyPalette(ColorMode.Dark, highContrast: false, accent: AccentChoice.Rose);
            await Task.Delay(80);
            CaptureTheme("kiyan-vurgu-koyu.png");
            window.ApplyPalette(ColorMode.Light, highContrast: false, accent: AccentChoice.Blue);
            await Task.Delay(80);
            CaptureTheme("kiyan-vurgu-acik.png");
            window.ApplyPalette(ColorMode.Dark, highContrast: false);
            results.Add("Sinyal göstergesi: Sentetik %62, sessiz çıkış, aygıt yok, çizilen çubuk ve sekme dışındayken durma geçti.");
            Click(window.TimerTab);
            Click(window.FocusPreset);
            Require(window.TimerTime.Text == "25:00" && window.CountdownMeter.Value == 0, "25 dakika önayarı");
            Click(window.TimerToggle);
            elapsed += TimeSpan.FromSeconds(750);
            window.RefreshTimer();
            var pausedGlyph = Ui.GetIcon(window.TimerToggle);
            Require(pausedGlyph is { IsFrozen: true } && ReferenceEquals(pausedGlyph, Glyphs.Parse(Glyphs.Pause)),
                "Zaman düğmesi paylaşılan donmuş simgeyi kullanır");
            elapsed += TimeSpan.FromMilliseconds(100);
            window.RefreshTimer(periodic: true);
            Require(window.CountdownMeter.Value > 50 && ReferenceEquals(pausedGlyph, Ui.GetIcon(window.TimerToggle)),
                "Ara karede simge aynı kalırken ilerleme güncellenir");
            elapsed -= TimeSpan.FromMilliseconds(100);
            window.RefreshTimer(periodic: true);
            Require(window.TimerTime.Text == "12:30" && window.CountdownMeter.Value == 50, "Geri sayımın yarısı");
            await Task.Delay(60);
            Require(window.CountdownMeter.Template.FindName("PART_Indicator", window.CountdownMeter) is Border { ActualWidth: > 100 },
                "Geri sayım çubuğu çizildi");
            CaptureTheme("kiyan-geri-sayim.png");
            Click(window.TimerToggle);
            elapsed += TimeSpan.FromMinutes(2);
            window.RefreshTimer();
            Require(window.TimerTime.Text == "12:30" && window.CountdownMeter.Value == 50 &&
                window.TimerStatus.Text == "Duraklatıldı", "Duraklatılınca sayaç ilerlemez");
            Click(window.TimerToggle);
            Click(window.Header);
            await window.RefreshAsync();
            Require(window.HeaderText.Text == "Zaman · 12:30", "Kapsülde kalan süre medyadan bağımsız görünür");
            window.ToggleOverlayVisibility();
            elapsed += TimeSpan.FromMinutes(13);
            window.ToggleOverlayVisibility();
            Require(window.HeaderText.Text == "Zaman · Süre doldu", "Gizliyken süre tamamlanır");
            Click(window.Header);
            window.RefreshTimer();
            Require(window.TimerStatus.Text == "Süre doldu" && window.CountdownMeter.Value == 100
                && !window.TimerToggle.IsEnabled, "Geri sayım bitti");
            Click(window.TimerReset);
            Require(window.TimerStatus.Text == "Hazır" && window.CountdownMeter.Value == 0, "Geri sayım sıfırlanır");
            Click(window.TimerToggle);
            elapsed += TimeSpan.FromSeconds(30);
            Click(window.AddMinuteButton);
            Require(window.TimerTime.Text == "25:30" && window.TimerStatus.Text == "Sürüyor"
                && AutomationProperties.GetName(window.AddMinuteButton) == "Geri sayıma bir dakika ekle",
                "Bir dakika eklemek çalışan sayacı durdurmaz");
            Click(window.TimerToggle);
            Click(window.AddMinuteButton);
            elapsed += TimeSpan.FromMinutes(1);
            window.RefreshTimer();
            Require(window.TimerTime.Text == "26:30" && window.TimerStatus.Text == "Duraklatıldı",
                "Bir dakika eklemek duraklatılmış sayacı başlatmaz");
            Click(window.TimerReset);
            Require(window.TimerTime.Text == "25:00" && !window.AddMinuteButton.IsVisible, "Sıfırla ilk süreye döner");
            Click(window.PomodoroPreset);
            Require(!window.AddMinuteButton.IsVisible, "Pomodoro süreleri sabit kalır");
            Click(window.MediaTab);
            elapsed += TimeSpan.FromMinutes(25);
            for (int wait = 0; wait < 40 && !window.PomodoroBreak; wait++) await Task.Delay(50);
            Require(window.PomodoroStep == 2 && window.MediaPane.IsVisible,
                "Medya sekmesi açıkken odak süresi biter ve sekme değişmeden mola başlar");
            Click(window.TimerTab);
            Require(window.TimerTime.Text == "5:00", "Mola süresi doğru gösterilir");
            window.ToggleOverlayVisibility();
            elapsed += TimeSpan.FromMinutes(5);
            for (int wait = 0; wait < 60 && window.PomodoroStep == 2; wait++) await Task.Delay(50);
            Require(!window.IsVisible && window.PomodoroStep == 3, "Gizli kapsülde mola biter, odak pencereyi açmadan başlar");
            window.ToggleOverlayVisibility();
            elapsed += TimeSpan.FromMinutes(25);
            window.RefreshTimer();
            Click(window.TimerReset);
            await Task.Yield();
            Require(window.PomodoroStep == 0 && window.TimerStatus.Text == "Hazır",
                "Sıfırlanan Pomodoro bekleyen geçişle yeniden başlamaz");
            Click(window.StopwatchMode);
            Click(window.TimerToggle);
            elapsed += TimeSpan.FromMilliseconds(7250);
            Click(window.LapButton);
            Click(window.StopwatchMode);
            elapsed += TimeSpan.FromMilliseconds(5001);
            Click(window.LapButton);
            Require(window.LapHistory.Items.Count == 2 && (string)window.LapHistory.Items[0] == "Tur 1  ·  00:07.250"
                && (string)window.LapHistory.Items[1] == "Tur 2  ·  00:12.251", "Milisaniye cinsinden iki kronometre turu");
            Click(window.LapView);
            Require((string)window.LapHistory.Items[0] == "Tur 1  ·  00:07.250"
                && (string)window.LapHistory.Items[1] == "Tur 2  ·  00:05.001", "Tur süreleri ardışık kayıtlardan hesaplanır");
            Click(window.TimerToggle);
            elapsed += TimeSpan.FromSeconds(10);
            window.RefreshTimer();
            Click(window.LapView);
            Require((string)window.LapHistory.Items[1] == "Tur 2  ·  00:12.251", "Toplam süreler korunur");
            Click(window.StopwatchMode);
            Require(window.LapHistory.Items.Count == 2 && window.TimerTime.Text == "00:12.251" && !window.LapButton.IsEnabled, "Duraklatılmış kronometre tur kaydetmez");
            window.ApplyPalette(ColorMode.Light, highContrast: true, accent: AccentChoice.Rose);
            Require(((SolidColorBrush)window.Shell.Background).Color == SystemColors.WindowColor &&
                ((SolidColorBrush)window.Foreground).Color == SystemColors.WindowTextColor &&
                ((SolidColorBrush)window.Resources["Accent"]).Color == SystemColors.HighlightColor, "Sistem yüksek kontrast renkleri");
            window.ApplyPalette(ColorMode.Light, highContrast: false);
            Require(((SolidColorBrush)window.Shell.Background).Color.R > 220, "Açık tema renkleri");
            var timerArtwork = new RenderTargetBitmap((int)Math.Ceiling(window.ActualWidth),
                (int)Math.Ceiling(window.ActualHeight), 96, 96, PixelFormats.Pbgra32);
            await Task.Delay(80);
            timerArtwork.Render(window.Shell);
            var timerEncoder = new PngBitmapEncoder();
            timerEncoder.Frames.Add(BitmapFrame.Create(timerArtwork));
            using (var file = File.Create(Path.Combine(folder, "kiyan-zaman.png"))) timerEncoder.Save(file);
            Click(window.TimerReset);
            Require(window.LapHistory.Items.Count == 0 && window.LapEmpty.IsVisible && window.TimerTime.Text == "00:00.000",
                "Kronometre sıfırlanınca tur geçmişi silinir");
            Click(window.TimerToggle);
            elapsed += TimeSpan.FromHours(1);
            window.RefreshTimer();
            Require(window.TimerTime.Text == "1:00:00.000", "Kronometre bir saatte sıfıra dönmez");
            elapsed += TimeSpan.FromHours(24) + TimeSpan.FromMilliseconds(61234);
            Click(window.LapButton);
            Require(window.TimerTime.Text == "25:01:01.234" && (string)window.LapHistory.Items[0] == "Tur 1  ·  25:01:01.234",
                "Kronometre ve turlarda gün geçince toplam saat korunur");
            for (int lap = 1; lap < 50; lap++) Click(window.LapButton);
            Require(window.LapHistory.Items.Count == 50 && !window.LapButton.IsEnabled, "Kronometre tur listesi sınırı");
            Click(window.TimerReset);
            results.Add("Zaman: Canlı ilerleme, duraklatma, gizliyken tamamlanma, kapsül durumu, sıfırlama, iki milisaniyeli tur ve saat biçimi geçti.");
            Click(window.AudioTab);
            Require(window.AudioLevel.Text == "%54", "Ses paneli açıldı");
            window.AudioSlider.BeginAdjustment(Key.PageDown, ModifierKeys.None);
            window.AudioSlider.Value -= window.AudioSlider.LargeChange;
            window.AudioSlider.EndAdjustment(Key.PageDown);
            Require(demoAudio.Read().Percent == 49, "Page Down ile ses beş puan azalır");
            window.AudioSlider.BeginAdjustment(Key.Home, ModifierKeys.None);
            window.AudioSlider.CancelAdjustment();
            window.AudioSlider.Value = 0;
            window.AudioSlider.EndAdjustment(Key.Home);
            Require(demoAudio.Read().Percent == 49, "İptal edilen ses değişikliği uygulanmaz");
            var volumePeer = UIElementAutomationPeer.CreatePeerForElement(window.AudioSlider);
            Require(volumePeer.GetName() == "Varsayılan ses aygıtı seviyesi", "Ses kaydırıcısının erişilebilir adı");
            ((IRangeValueProvider)volumePeer.GetPattern(PatternInterface.RangeValue)).SetValue(71);
            Require(demoAudio.Read().Percent == 71, "Ses kaydırıcısı");
            window.AdjustVolume(2);
            Require(demoAudio.Read().Percent == 73, "Ses kademesi");
            window.AdjustVolume(100);
            Require(demoAudio.Read().Percent == 100, "Ses üst sınırı");
            Click(window.Mute);
            Require(demoAudio.Read().Muted && Equals(window.Mute.Content, "Sesi aç"), "Sessize alma");
            Click(window.Mute);
            Require(!demoAudio.Read().Muted, "Sesi açma");
            var mixerSession = new AppVolume(42, "Demo", .5f, false, "speaker");
            mixerSession.Instances.Add("A");
            Require(mixerSession.Matches("speaker", 42, "A") && !mixerSession.Matches("headphones", 42, "A")
                && !mixerSession.Matches("speaker", 42, "B"), "Karıştırıcı eski menüden başka oturumu değiştirmez");
            int mixWrites = 0;
            var mixLabel = new TextBlock();
            var mixSlider = CapsuleWindow.MixerSlider(mixerSession, mixLabel, _ => ++mixWrites != 2);
            mixSlider.Value = 68;
            mixSlider.Value = 82;
            Require(mixWrites == 2 && mixSlider.Value == 68 && mixLabel.Text == "%68"
                && AutomationProperties.GetItemStatus(mixSlider) == "Ses aygıtına ulaşılamadı", "Başarısız ses değişimi geri alınır");
            mixSlider.Value = 70;
            Require(mixWrites == 3 && mixLabel.Text == "%70" && mixSlider.ToolTip is null, "Başarılı işlem hata etiketini kaldırır");
            var mixerChanges = new List<(uint Pid, bool Muted)>();
            var appMute = CapsuleWindow.MixerMuteButton(new AppVolume(42, "Demo", .6f, false),
                (app, muted) => { mixerChanges.Add((app.ProcessId, muted)); return true; });
            Click(appMute);
            Require(AutomationProperties.GetName(appMute) == "Demo · Sesi aç" &&
                AutomationProperties.GetItemStatus(appMute) == "Sessiz", "Karıştırıcı sessiz durumunu açıklar");
            Click(appMute);
            Require(mixerChanges is [(42, true), (42, false)] && !demoAudio.Read().Muted,
                "Uygulama sessizi yalnız seçilen süreci değiştirir");
            var unavailable = CapsuleWindow.MixerMuteButton(new AppVolume(43, "Kapalı", .4f, true), (_, _) => false);
            Click(unavailable);
            Require(unavailable.Content is "Sesi aç" && AutomationProperties.GetItemStatus(unavailable) == "Ses aygıtına ulaşılamadı",
                "Ulaşılamayan oturumda düğme yanlış durum göstermez");
            await Task.Delay(80);
            timerArtwork = new RenderTargetBitmap((int)Math.Ceiling(window.ActualWidth),
                (int)Math.Ceiling(window.ActualHeight), 96, 96, PixelFormats.Pbgra32);
            timerArtwork.Render(window.Shell);
            var audioEncoder = new PngBitmapEncoder();
            audioEncoder.Frames.Add(BitmapFrame.Create(timerArtwork));
            using (var file = File.Create(Path.Combine(folder, "kiyan-ses.png"))) audioEncoder.Save(file);
            Click(window.ShortcutsTab);
            Click(window.TimerTab);
            Click(window.ShortcutsTab);
            window.UpdateLayout();
            Require(window.ShortcutsPane.IsVisible && window.ShortcutList.Items.Count == 3 && !ShortcutButton(0).IsEnabled,
                "Üç kısayol ve boş yer");
            selection = sampleFolder;
            window.AssignShortcut(0, ShortcutKind.Folder);
            selection = sampleApp;
            window.AssignShortcut(1, ShortcutKind.Application);
            selection = null;
            window.AssignShortcut(1, ShortcutKind.Application);
            window.UpdateLayout();
            Click(ShortcutButton(0));
            Require(launched == sampleFolder, "Klasör başlatma yolu");
            Click(ShortcutButton(1));
            Require(launched == sampleApp, "Uygulama başlatma yolu ve seçim iptali");
            Require(AutomationProperties.GetAcceleratorKey(ShortcutButton(0)) == "Ctrl+1"
                && window.TryLauncherKey(Key.NumPad1, ModifierKeys.Control, false) && launched == sampleFolder,
                "Sayısal tuş takımı ve ekran okuyucu aynı kısayolu kullanır");
            launched = null;
            Require(window.TryLauncherKey(Key.D2, ModifierKeys.Control, true)
                && !window.TryLauncherKey(Key.D3, ModifierKeys.Control, false)
                && !window.TryLauncherKey(Key.D0, ModifierKeys.Control, false)
                && !window.TryLauncherKey(Key.D1, ModifierKeys.Control | ModifierKeys.Alt, false)
                && launched is null, "Basılı tuş, boş ve gizli yuvalar, AltGr uygulama başlatmaz");
            var destinations = window.ShortcutDestinations(0)!;
            Require(destinations.Items.Count == 2 && window.ShortcutDestinations(2) is null, "Yalnız diğer görünür yuvalar hedef olur");
            ((MenuItem)destinations.Items[0]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Require(window.ShortcutPath(0) == sampleApp && window.ShortcutPath(1) == sampleFolder, "Dolu hedef iki kısayolun yerini değiştirir");
            ((MenuItem)destinations.Items[1]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Require(window.ShortcutPath(2) is null, "Eski menü yeni sırayı değiştirmez");
            ((MenuItem)window.ShortcutDestinations(1)!.Items[1]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Require(window.ShortcutPath(1) is null && window.ShortcutPath(2) == sampleFolder
                && window.QuickLaunch.Items.Count == 2, "Boş yuvaya taşıma simgeyi çoğaltmaz");
            ((MenuItem)window.ShortcutDestinations(0)!.Items[0]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            ((MenuItem)window.ShortcutDestinations(2)!.Items[0]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            window.UpdateLayout();
            Require(window.ShortcutPath(0) == sampleFolder && window.ShortcutPath(1) == sampleApp,
                "Taşıma geri alınabilir");
            var settings = Path.Combine(fixtures, "kısayol-tercihleri.json");
            new OverlayPreferences(ShortcutPaths: [sampleFolder, sampleApp, null], Shake: ShakeSensitivity.High,
                Accent: AccentChoice.Amber, Colors: ColorMode.Windows, Shape: TopShape.Notch, VisibilityHotkey: true,
                DoubleClickToExpand: true, HoverResponse: EdgeResponse.Deliberate,
                ArtworkAmbience: true, Clock: IdleClockStyle.Dots, ClockWhilePlaying: true, TopOffset: -40, BottomOffset: 65,
                ThinLine: true, DoubleClickThinLine: true, Tabs: TabAppearance.Dots).Save(settings);
            Require(OverlayPreferences.Load(settings).ShortcutPaths is [var savedFolder, var savedApp, null]
                && savedFolder == sampleFolder && savedApp == sampleApp, "Tercih dosyasında üç yer ve Türkçe yollar");
            Require(OverlayPreferences.Load(settings).Shake == ShakeSensitivity.High
                && new OverlayPreferences().Shake == ShakeSensitivity.Off, "Sallama tercihi kaydedildi ve varsayılan kapalı");
            Require(OverlayPreferences.Load(settings) is { Accent: AccentChoice.Amber, Colors: ColorMode.Windows }
                && new OverlayPreferences() is { Accent: AccentChoice.Mint, Colors: ColorMode.Dark }, "Tema tercihleri ve varsayılanlar");
            Require(OverlayPreferences.Load(settings).Shape == TopShape.Notch
                && new OverlayPreferences().Shape == TopShape.Capsule, "Üst kenar biçimi tercihi ve varsayılan");
            Require(OverlayPreferences.Load(settings).VisibilityHotkey && !new OverlayPreferences().VisibilityHotkey,
                "Klavye kısayolu tercihi ve varsayılan kapalı");
            Require(OverlayPreferences.Load(settings) is { DoubleClickToExpand: true, HoverResponse: EdgeResponse.Deliberate }
                && new OverlayPreferences() is { DoubleClickToExpand: false, HoverResponse: EdgeResponse.Balanced },
                "Çift tıklama ve kenar sürelerinin kalıcı tercihleri");
            Require(OverlayPreferences.Load(settings) is { ArtworkAmbience: true, Clock: IdleClockStyle.Dots, ClockWhilePlaying: true }
                && new OverlayPreferences() is { ArtworkAmbience: false, Clock: IdleClockStyle.Off, ClockWhilePlaying: false },
                "Kapak arka planı ve saat tercihleri");
            Require(OverlayPreferences.Load(settings) is { TopOffset: -40, BottomOffset: 65 }
                && new OverlayPreferences() is { TopOffset: 0, BottomOffset: 0 }, "Yatay konumlar bağımsız kaydedilir");
            Require(OverlayPreferences.Load(settings) is { ThinLine: true, DoubleClickThinLine: true }
                && new OverlayPreferences() is { ThinLine: false, DoubleClickThinLine: false }, "İnce şerit tercihleri");
            Require(OverlayPreferences.Load(settings).Tabs == TabAppearance.Dots &&
                new OverlayPreferences().Tabs == TabAppearance.Icons, "Sekme görünümü kaydedilir ve varsayılan simgedir");
            new OverlayPreferences(Surface: SurfaceStyle.Lavender, Seek: SeekStyle.Wave, SideOffset: 30, LineThickness: 7,
                AutoRetract: false, TrackPopup: true, TimerSound: false, ClipLimit: 50).Save(settings);
            Require(OverlayPreferences.Load(settings) is { Surface: SurfaceStyle.Lavender, Seek: SeekStyle.Wave, SideOffset: 30,
                LineThickness: 7, AutoRetract: false, TrackPopup: true, TimerSound: false, ClipLimit: 50 }
                && new OverlayPreferences() is { Surface: SurfaceStyle.Black, Seek: SeekStyle.Classic, SideOffset: 0, LineThickness: 4,
                    AutoRetract: true, TrackPopup: false, TimerSound: true, LaunchAtStartup: false, ClipLimit: 20 },
                "Yüzey, ilerleme stili, yan konum, çizgi kalınlığı, geri çekilme, bildirim ve pano sınırı tercihleri");
            File.WriteAllText(settings, "{\"Monitor\":null,\"ClipExclusions\":null,\"Language\":7,\"ClipLimit\":30}");
            Require(OverlayPreferences.Load(settings) is { Monitor: "", ClipExclusions: "", Language: UiLanguage.Turkish, ClipLimit: 30 }
                && OverlayPreferences.Load(settings).ClipExclusions.Split(',', StringSplitOptions.RemoveEmptyEntries).Length == 0,
                "Elle düzenlenmiş tercihte null dize ve geçersiz dil varsayılana döner");
            File.WriteAllText(settings, "{\"ClipExclusions\":\"Parola,Kasa\",\"Language\":1}");
            Require(OverlayPreferences.Load(settings) is { ClipExclusions: "Parola,Kasa", Language: UiLanguage.English },
                "Geçerli pano dışlamaları ve dil korunur");
            File.Delete(sampleApp);
            launched = null;
            Click(ShortcutButton(1));
            Require(launched is null && window.ShortcutStatus.Text.StartsWith("Hedef bulunamadı"), "Eksik hedef açılmaz");
            window.UpdateShortcut(1, null);
            window.UpdateLayout();
            Require(!ShortcutButton(1).IsEnabled, "Kısayolu kaldırma");
            selection = "ornek.exe";
            window.AssignShortcut(2, ShortcutKind.Application);
            Require(!ShortcutButton(2).IsEnabled && window.ShortcutStatus.Text.StartsWith("Yerel"), "Göreli yol reddedildi");
            selection = sampleApp;
            File.WriteAllBytes(sampleApp, []);
            window.AssignShortcut(1, ShortcutKind.Application);
            for (int wait = 0; wait < 60 && (window.HasAnimatedProperties ||
                Math.Abs(window.ActualHeight - window.ExpectedExpandedHeight) > .5); wait++) await Task.Delay(50);
            window.UpdateLayout();
            Require(!window.HasAnimatedProperties && Math.Abs(window.ActualHeight - DockLayout.WideLaunchHeight) <= .5
                && Math.Abs(window.ActualWidth - DockLayout.WideLaunchWidth) <= .5,
                $"Kısayol son yerleşimi: {window.ActualWidth}×{window.ActualHeight}, hedef {window.Width}×{window.Height}, animasyon {window.HasAnimatedProperties}");
            var shortcutsImage = new RenderTargetBitmap((int)Math.Ceiling(window.ActualWidth),
                (int)Math.Ceiling(window.ActualHeight), 96, 96, PixelFormats.Pbgra32);
            shortcutsImage.Render(window.Shell);
            var shortcutsEncoder = new PngBitmapEncoder();
            shortcutsEncoder.Frames.Add(BitmapFrame.Create(shortcutsImage));
            using (var file = File.Create(Path.Combine(folder, "kiyan-kisayollar.png"))) shortcutsEncoder.Save(file);
            results.Add("Kısayollar: Üç yer, uygulama ve klasör yolu, iptal, bulunamayan hedef, kaldırma ve dosyaya yazıp okuma geçti. Windows Shell çağrısı taklit edildi.");
            Click(window.ClipboardTab);
            Require(window.ClipboardPane.IsVisible && window.ClipMode.Text == "Otomatik kayıt kapalı", "Pano varsayılan kapalı");
            window.UpdateLayout();
            Require(window.ClipEnable.IsVisible && window.ClipEmpty.IsVisible, "Boş panoda otomatik kaydı açan düğme görünür");
            await Task.Delay(500);
            window.UpdateLayout();
            CaptureTheme("kiyan-pano-kapali.png");
            Click(window.ClipEnable);
            Require(window.Preferences.CaptureClipboard && !window.ClipEnable.IsVisible, "Düğme otomatik kaydı açar ve kaybolur");
            window.SetPreferences(window.Preferences with { CaptureClipboard = false });
            Require(window.ClipEnable.IsVisible, "Kayıt kapatılınca düğme geri gelir");
            (string Sample, ClipKind Kind)[] samples =
            [
                ("Örnek toplantı notu", ClipKind.Text), ("https://example.org/kiyan", ClipKind.Link),
                ("const deneme = 42;", ClipKind.Code), ("#95E1C8", ClipKind.Color)
            ];
            foreach (var (sample, kind) in samples)
            {
                demoClipboard.Content = ClipEntry.FromText(sample);
                Require(demoClipboard.Content?.Kind == kind, $"Pano kategorisi {kind}");
                Click(window.ClipAdd);
            }
            var colorPixel = BitmapSource.Create(1, 1, 96, 96, PixelFormats.Bgra32, null,
                new byte[] { 0xC8, 0xE1, 0x95, 0xFF }, 4);
            var picture = ClipEntry.FromImage(colorPixel) ?? throw new InvalidOperationException("Pano görseli kodlanamadı.");
            demoClipboard.Content = picture;
            Click(window.ClipAdd);
            Click(window.ClipAdd);
            Require(window.ClipList.Items.Count == 5 && demoShelf.Entries[0].Matches(picture),
                $"Yinelenen pano kaydı ve PNG ({window.ClipStatus.Text})");
            var savedShelf = new ClipboardShelf(shelfFile);
            savedShelf.Reload();
            Require(savedShelf.Entries.Count == 5 && savedShelf.Entries[0].ReadImage()?.PixelWidth == 1,
                "Görsel yeniden yükleme ve DPAPI");
            Require(!System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(shelfFile)).Contains("example.org"),
                "Pano dosyasında açık içerik yok");
            var imageData = WindowsClipboard.ToDataObject(picture);
            Require(imageData.GetImage()?.PixelWidth == 1, "Görsel taşıma nesnesi");
            imageData.SetData("CanIncludeInClipboardHistory", new MemoryStream(new byte[4]));
            Require(WindowsClipboard.IsExcluded(imageData), "Pano geçmişine kapalı işaret");
            string windowsFolder = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            var copiedFiles = new DataObject();
            copiedFiles.SetData(DataFormats.FileDrop, new[] { windowsFolder, Path.Combine(windowsFolder, "explorer.exe"), @"C:\yok\yok.txt" });
            Require(WindowsClipboard.Files(copiedFiles) is [{ Kind: ClipKind.File } firstFile, { Kind: ClipKind.File }] && firstFile.Text == windowsFolder
                && WindowsClipboard.Files(new DataObject("metin")).Length == 0, "Gezgin'den kopyalanan dosya ve klasörler kaydedilir");
            demoClipboard.Write(ClipEntry.FromText("Otomatik kayıt denemesi")!);
            window.PollClipboard();
            window.PollClipboard();
            Require(demoShelf.Entries.Count == 6 && demoShelf.Entries[0].Text == "Otomatik kayıt denemesi",
                "Yalnızca değişen pano sırası kaydedilir");
            window.ClipFilter.SelectedIndex = (int)ClipKind.Link + 1;
            Require(window.ClipList.Items.Count == 1, "Pano kategori filtresi");
            window.ClipList.SelectedIndex = 0;
            Click(window.ClipCopy);
            Require(demoClipboard.Content?.Text == "https://example.org/kiyan", "Bağlantı panoya geri yazıldı");
            Click(window.ClipRemove);
            Require(window.ClipList.Items.Count == 0 && demoShelf.Entries.Count == 5, "Seçili pano kaydı silindi");
            window.ClipFilter.SelectedIndex = 0;
            window.ClipList.SelectedIndex = 1;
            await Task.Delay(80);
            var shelfImage = new RenderTargetBitmap((int)Math.Ceiling(window.ActualWidth),
                (int)Math.Ceiling(window.ActualHeight), 96, 96, PixelFormats.Pbgra32);
            shelfImage.Render(window.Shell);
            var shelfEncoder = new PngBitmapEncoder();
            shelfEncoder.Frames.Add(BitmapFrame.Create(shelfImage));
            using (var file = File.Create(Path.Combine(folder, "kiyan-pano.png"))) shelfEncoder.Save(file);
            Click(window.ClipPin);
            window.ClipSearch.Text = "toplantı";
            demoClipboard.Content = ClipEntry.FromText("Yeni seçim");
            Click(window.ClipAdd);
            Require(demoShelf.Entries[0].Pinned && window.ClipList.SelectedItem is ClipEntry { Text: "Yeni seçim" }
                && window.ClipSearch.Text == "", "Ekleme, sabit kart yerine filtre dışında kalan yeni kaydı gösterir");
            Click(window.ClipCopy);
            Require(demoClipboard.Content?.Text == "Yeni seçim", "Eklenen kayıt doğru kopyalanır");
            string longNote = new string('a', 400) + "\r\nToplantı gündemi";
            demoClipboard.Content = ClipEntry.FromText(longNote);
            Click(window.ClipAdd);
            window.ClipSearch.Text = "gündem";
            Require(window.ClipList.Items.Count == 1 && window.ClipList.SelectedItem is ClipEntry note
                && note.Text == longNote && window.ClipCount.Text == "1 kayıt · 7 toplam",
                "Pano araması ilk satır ve kart önizlemesi dışındaki metni de bulur");
            window.ClipFilter.SelectedIndex = (int)ClipKind.Code + 1;
            Require(window.ClipList.Items.Count == 0, "Metin araması kategori filtresini korur");
            window.ClipSearch.Clear();
            window.ClipFilter.SelectedIndex = 0;
            Click(window.ClipClear);
            Require(demoShelf.Entries.Count == 0 && !File.Exists(shelfFile), "Raf temizleme, şifreli dosya kaldırıldı");
            // Dosya kartları: önizleme ya da büyük simge, altında ad ve klasör; renk örneği yazının üstüne binmez.
            string longFile = Path.Combine(folder, "Aralık ayı toplantı notları ve görev dağılımı son hâli.txt");
            File.WriteAllText(longFile, "deneme");
            string pictureFile = Path.Combine(folder, "kiyan-kisayollar.png");
            demoShelf.Add(ClipEntry.FromText("#95E1C8")!);
            window.KeepFiles([longFile, pictureFile, windowsFolder]);
            demoShelf.Reload();
            Click(window.MediaTab);
            Click(window.ClipboardTab);
            var fileClip = ClipEntry.FromFile(pictureFile)!;
            Require(fileClip.FilePreview is { PixelWidth: > 112, IsFrozen: true } && ClipEntry.FromFile(windowsFolder)!.FilePreview is { PixelWidth: >= 112 }
                && fileClip.Body == "kiyan-kisayollar.png" && fileClip.Hint == pictureFile && fileClip.Folder == Path.GetFileName(folder),
                $"Dosya kartı: resimde önizleme, klasörde net simge, ad ve klasör ({fileClip.FilePreview?.PixelWidth}, {ClipEntry.FromFile(windowsFolder)!.FilePreview?.PixelWidth}, {fileClip.Body}, {fileClip.Folder})");
            await Task.Delay(900);
            window.UpdateLayout();
            Require(window.ClipList.Items.Count == 4, "Dosya ve renk kartları rafta");
            CaptureTheme("kiyan-pano-dosyalar.png");
            demoShelf.Clear();
            File.Delete(longFile);
            results.Add("Pano: Beş kategori, tekrar kaydının önlenmesi, filtre, kopyalama, görsel taşıma nesnesi, sentetik değişiklik algılama, geçmiş dışı işareti, DPAPI yaz/oku ve temizleme geçti. Sistem panosuna erişilmedi.");
            Click(window.Header);
            // Yavaş makinede (GitHub Actions) animasyon 320 ms'de bitmeyebilir: en fazla 2 sn bekle. Arada çıkan bir bildirim
            // (ör. pano temizlendi) kapsülü bildirim genişliğine açar; kapanma denetimi bildirimden bağımsız olmalı.
            for (int wait = 0; wait < 20 && (window.ActualWidth >= 245 || window.Panel.IsVisible); wait++)
            {
                window.ClearNotice();
                await Task.Delay(100);
            }
            Require(window.ActualWidth < 245 && !window.Panel.IsVisible,
                $"Kapsül animasyonla kapandı (genişlik {window.ActualWidth:0}, panel {(window.Panel.IsVisible ? "açık" : "kapalı")}, etkinlik {window.Activities.Count})");
            window.UpdateHover(0, atEdge: true, overPanel: false);
            window.UpdateHover(250, atEdge: true, overPanel: false);
            Require(!window.Panel.IsVisible, "Elle kapatınca imleç ayrılana kadar yeniden açılmaz");
            window.UpdateHover(260, atEdge: false, overPanel: false);
            window.UpdateHover(300, atEdge: true, overPanel: false);
            window.UpdateHover(499, atEdge: true, overPanel: false);
            Require(!window.Panel.IsVisible, "Kısa kenar teması açmaz");
            window.UpdateHover(500, atEdge: true, overPanel: false);
            Require(window.Panel.IsVisible, "Kenar bekleme süresi dolunca açılır");
            Click(window.MediaTab);
            Click(window.PinPanel);
            window.UpdateHover(505, atEdge: false, overPanel: false);
            window.UpdateHover(1000, atEdge: false, overPanel: false);
            Require(window.Panel.IsVisible && Equals(window.PinPanel.Content, "Sabit"), "Sabitleme kenardan kapanmayı durdurur");
            Click(window.PinPanel);
            results.Add("Medya eylemleri: Seçili oynatıcıyı açma (taklit), durdurma ve sabitleme geçti. Harici oynatıcı açılmadı.");
            window.UpdateHover(1030, atEdge: false, overPanel: false);
            window.UpdateHover(1400, atEdge: false, overPanel: true);
            window.UpdateHover(1500, atEdge: false, overPanel: true);
            Require(window.Panel.IsVisible, "İmleç paneldeyken açık kalır");
            window.UpdateHover(1530, atEdge: false, overPanel: false);
            window.UpdateHover(1979, atEdge: false, overPanel: false);
            Require(window.Header.Expanded && window.Panel.IsVisible, "449 ms sonra kapanma başlamaz");
            window.UpdateHover(1980, atEdge: false, overPanel: false);
            Require(!window.Header.Expanded, "450 ms sonra kapanma başlar");
            // WPF tamamlanma geri çağrısı, yoğun makinelerde bir sonraki çizim turunu bekleyebilir.
            for (int wait = 0; wait < 40 && window.Panel.IsVisible; wait++)
                await Task.Delay(50);
            Require(!window.Panel.IsVisible, "İmleç uzaklaşınca kapanma animasyonu tamamlanır");
            Require(BarBridge.FreshId("a1b2|1000", 1200) == "a1b2" && BarBridge.FreshId("a1b2|1000", 1301) is null
                && BarBridge.FreshId("a1b2|1000", 900) is null && BarBridge.FreshId("../x|1000", 1000) is null
                && BarBridge.FreshId("a1b2", 1000) is null && BarBridge.FreshId("|1000", 1000) is null
                && BarBridge.FreshId("a1|1000|2561,1", 1000) == "a1" && BarBridge.FreshId("a1|1000|x,1", 1000) is null
                && BarBridge.Origin("a1|1000|-1919,1") == new System.Drawing.Point(-1919, 1) && BarBridge.Origin("a1|1000") is null, "YASB isteği yalnız taze ve düzgünse kabul edilir");
            var barWindow = new Rect(1163, 10, 224, 32);
            Require(CapsuleWindow.InBarStrip(new(1100, 3), barWindow, 0, 720) && !CapsuleWindow.InBarStrip(new(700, 3), barWindow, 0, 720)
                && !CapsuleWindow.InBarStrip(new(1275, 10), barWindow, 0, 720) && !CapsuleWindow.InBarStrip(new(1275, -1), barWindow, 0, 720),
                "Üst şerit açılış animasyonunda da paneli açık tutar");
            string bridgeFolder = Path.Combine(folder, "yasb-kopru");
            int bridgeOpens = 0;
            bool bridgeAnswer = true;
            using (var bridge = new BarBridge(bridgeFolder, _ => { bridgeOpens++; return Task.FromResult(bridgeAnswer); }))
            {
                string answer = Path.Combine(bridgeFolder, BarBridge.AnswerName);
                File.WriteAllText(Path.Combine(bridgeFolder, BarBridge.RequestName), $"ilk|{BarBridge.Now}");
                for (int wait = 0; wait < 40 && !File.Exists(answer); wait++) await Task.Delay(25);
                await Task.Delay(150);
                Require(bridgeOpens == 1 && File.ReadAllText(answer) == "ilk", $"YASB isteği bir kez işlenir ve yanıtlanır ({bridgeOpens})");
                bridgeAnswer = false;
                File.WriteAllText(Path.Combine(bridgeFolder, BarBridge.RequestName), $"iki|{BarBridge.Now}");
                for (int wait = 0; wait < 40 && bridgeOpens < 2; wait++) await Task.Delay(25);
                await Task.Delay(100);
                Require(bridgeOpens == 2 && File.ReadAllText(answer) == "ilk", "Panel açılamazsa yanıt yazılmaz (YASB kendi dashboard'unu açar)");
            }
            Require(window.OpenFromBar() && window.Header.Expanded && window.OpenFromBar() && window.Header.Expanded,
                "Şeritten açılır, ikinci istek kapatmaz");
            Click(window.Header);
            Require(!window.Header.Expanded, "Şeritten açılan panel başlıktan kapanır");
            for (int wait = 0; wait < 40 && window.Panel.IsVisible; wait++) await Task.Delay(50);
            if (System.Windows.Forms.Screen.AllScreens.FirstOrDefault(screen => !screen.Primary) is { } secondScreen)
            {
                Require(window.OpenFromBar(secondScreen.Bounds.Location) && window.BarDisplay == secondScreen.DeviceName && window.Header.Expanded,
                    "İkinci ekranın şeridi paneli o ekranda açar");
                Click(window.Header);
                for (int wait = 0; wait < 40 && window.BarDisplay is not null; wait++) await Task.Delay(50);
                Require(window.BarDisplay is null && !window.Header.Expanded, "Kapanınca kapsül ayarlardaki ekrana döner");
            }
            window.ToggleOverlayVisibility();
            Require(!window.OpenFromBar() && !window.IsVisible, "F10 ile gizliyken şerit Kiyan'ı açmaz");
            window.ToggleOverlayVisibility();
            for (int wait = 0; wait < 40 && (window.Panel.IsVisible || !window.IsVisible); wait++) await Task.Delay(50);
            results.Add("YASB köprüsü: Taze istek, tek işleme, yanıt, F10 gizliliği ve şerit alanı geçti.");
            motion = false;
            Click(window.Header);
            Require(window.Width == window.ExpectedExpandedWidth && window.Panel.Opacity == 1 && window.Panel.IsVisible, "Azaltılmış hareketle anında açılma");
            var beforeResize = window.Preferences;
            window.SetPreferences(beforeResize with { TextScale = 125, WideIsland = false });
            Require(window.Width == 1.25 * DockLayout.ExpandedWidth && window.Height == 1.25 * DockLayout.ExpandedHeight,
                "Açık panel ölçek ve kart düzeni değişikliğine anında uyar");
            window.SetPreferences(beforeResize with { TextScale = 125, WideIsland = true });
            window.FitWorkspace(1349, 1.5);
            Require(!window.WideIsland && window.Preferences.WideIsland && window.Width == DockLayout.ExpandedWidth * 1.25,
                "Dar çalışma alanında geniş ada tercihi korunarak kart kullanılır");
            window.FitWorkspace(1350, 1.5);
            Require(window.WideIsland && window.Width == DockLayout.WideWidth * 1.25,
                "Alan yeterli olunca geniş ada kendiliğinden geri gelir");
            window.SetPreferences(beforeResize);
            Click(window.Header);
            Require(window.Width == DockLayout.TopWidth && window.Panel.Opacity == 0 && !window.Panel.IsVisible, "Azaltılmış hareketle anında kapanma");
            var idleBefore = window.Preferences;
            var idleOnly = idleBefore with { EdgeTrigger = false, AutoRetract = false, Shake = ShakeSensitivity.Off, IdleHide = true };
            Require(CapsuleWindow.NeedsPointer(idleOnly, true, false, false)
                && !CapsuleWindow.NeedsPointer(idleOnly, false, false, false)
                && CapsuleWindow.NeedsPointer(idleOnly with { Shake = ShakeSensitivity.High }, false, false, false),
                "Boşta gizleme tek başına çalışır, gizli pencerede yalnız sallama izlenir");
            window.SetPreferences(idleOnly);
            window.SetIdleVisibility(false);
            Require(!window.Shell.IsHitTestVisible && window.Shell.Opacity == 0, "Boşta gizlenen kapsül tıklamayı engellemez");
            window.SetPreferences(idleOnly with { IdleHide = false });
            Require(window.Shell.IsHitTestVisible && window.Shell.Opacity == 1, "Boşta gizleme kapanınca kapsül anında geri gelir");
            window.SetPreferences(idleBefore);
            window.ShowNotice(Glyphs.Sun, "Önceki bildirim");
            Require(window.NoticeVisible, "Gizlemeden önce bildirim açık");
            window.ToggleOverlayVisibility();
            Require(!window.IsVisible && !window.NoticeVisible, "Gizlenirken eski bildirim kapanır");
            window.ToggleOverlayVisibility();
            Require(window.IsVisible && Native.IsPassive(handle) && Native.Foreground != handle, "Sallamayla odaksız geri gelir");
            var originalDisplay = window.Preferences;
            var monitors = Screen.AllScreens;
            foreach (var monitor in monitors)
            {
                var target = originalDisplay with { Monitor = monitor.DeviceName, FollowCursor = false, HideFullscreen = true };
                window.SetPreferences(target);
                Require(window.CurrentDisplay == monitor.DeviceName && window.IsVisible, "Monitör seçimi kapsüle yansır");
                Click(window.Header);
                fullscreenDisplay = monitor.DeviceName;
                window.SetPreferences(target);
                Require(!window.IsVisible && window.Panel.Visibility == Visibility.Collapsed, "Tam ekranda kapsül kapanır");
                window.ShowNotice(Glyphs.Sun, "Gizli bildirim");
                Require(!window.NoticeVisible && !window.IsVisible, "Tam ekranda yeni gösterge açılmaz");
                var other = monitors.FirstOrDefault(s => s.DeviceName != monitor.DeviceName);
                if (other is not null)
                {
                    window.SetPreferences(target with { Monitor = other.DeviceName });
                    Require(window.IsVisible && window.CurrentDisplay == other.DeviceName, "Diğer ekranda kapsül görünür");
                }
                window.SetPreferences(target with { HideFullscreen = false });
                Require(window.IsVisible, "Tam ekranda gizleme tercihine uyulur");
                fullscreenDisplay = null;
                window.SetPreferences(target);
                Require(window.IsVisible && Native.IsPassive(handle) && Native.Foreground != handle,
                    "Tam ekrandan dönüşte kapsül odak almaz");
            }
            window.SetPreferences(originalDisplay);
            results.Add($"Ekran geçişi: {monitors.Length} gerçek ekran, sentetik tam ekran durumuyla gizlenme, diğer ekranda görünme ve odaksız dönüş geçti.");
            int registrations = 0, unregistrations = 0;
            bool foregroundAllows = true, available = false;
            using (var hotkey = new OverlayHotkey(() => foregroundAllows, window.ToggleOverlayVisibility,
                _ => { registrations++; return available; }, _ => unregistrations++))
            {
                hotkey.Update(handle, eligible: false);
                Require(registrations == 0, "Kapalı kısayol kaydedilmez");
                hotkey.Update(handle, eligible: true);
                hotkey.Update(handle, eligible: true);
                Require(hotkey.RegistrationFailed && registrations == 1, "Çakışan kısayol tekrar tekrar denenmez");
                hotkey.Update(handle, eligible: false);
                available = true;
                hotkey.Update(handle, eligible: true);
                Require(hotkey.Registered && registrations == 2, "Uygun duruma dönünce kayıt yenilenir");
                var message = new MSG
                {
                    hwnd = IntPtr.Zero, message = OverlayHotkey.Message, wParam = new IntPtr(OverlayHotkey.Id),
                    lParam = new IntPtr((OverlayHotkey.KeyH << 16) | OverlayHotkey.Alt)
                };
                ComponentDispatcher.RaiseThreadMessage(ref message);
                Require(window.IsVisible, "Farklı pencerenin kısayol iletisi yoksayıldı");
                message.hwnd = handle;
                Require(ComponentDispatcher.RaiseThreadMessage(ref message) && !window.IsVisible,
                    "Klavye kısayolu paneli gizledi");
                Require(ComponentDispatcher.RaiseThreadMessage(ref message) && window.IsVisible && Native.Foreground != handle,
                    "Klavye kısayolu paneli odak almadan gösterdi");
                foregroundAllows = false;
                ComponentDispatcher.RaiseThreadMessage(ref message);
                Require(window.IsVisible && !hotkey.Registered && unregistrations == 1,
                    "Korunan ön plan durumunda kısayol serbest bırakılır");
                foregroundAllows = true;
                hotkey.Update(handle, eligible: true);
            }
            Require(unregistrations == 2, "Kapanışta kısayol kaydı kaldırılır");
            results.Add("Alt+H: Uygulama içi WM_HOTKEY yönlendirme, çakışma, odaksız görünürlük ve kayıt bırakma geçti. Windows'ta fiziksel kısayol kaydedilmedi.");
            window.SetPreferences(new(Shape: TopShape.Notch));
            window.UpdateLayout();
            Require(window.Width == DockLayout.TopWidth && window.Height == DockLayout.NotchHeight && window.NotchAccent.IsVisible &&
                window.Shell.CornerRadius.TopLeft == 0 && window.Shell.CornerRadius.BottomLeft == 16,
                "Üst çentik görünümü ve ölçüleri");
            Click(window.Header);
            window.UpdateLayout();
            Require(window.Width == window.ExpectedExpandedWidth && window.Height == window.ExpectedExpandedHeight && window.Panel.IsVisible && window.NotchAccent.IsVisible,
                "Çentik genişleyince panel açık");
            CaptureTheme("kiyan-ust-centik.png");
            Click(window.Header);
            window.SetPreferences(new(Edge: DockEdge.Left, Shape: TopShape.Notch));
            window.UpdateLayout();
            Require(window.Width == 44 && window.Height == 96 && window.SideGrip.IsVisible && !window.WideHeader.IsVisible &&
                !window.NotchAccent.IsVisible && window.Shell.CornerRadius.TopLeft < window.Shell.CornerRadius.TopRight,
                "Solda dikey tutamak");
            CaptureTheme("kiyan-sol-tutamak.png");
            Click(window.Header);
            Require(window.Width == window.ExpectedExpandedWidth && window.Height == window.ExpectedExpandedHeight && window.TabStrip.IsVisible && window.Panel.IsVisible,
                "Dikey tutamak paneli açar");
            Click(window.Header);
            window.SetPreferences(new(Edge: DockEdge.Right));
            window.UpdateLayout();
            Require(window.Width == 44 && window.Height == 96 && window.SideGrip.IsVisible &&
                window.Shell.CornerRadius.TopRight < window.Shell.CornerRadius.TopLeft, "Sağda dikey tutamak");
            CaptureTheme("kiyan-sag-tutamak.png");
            results.Add("Yerleşim: Üst çentik, iki yanda dikey tutamak, çalışma alanı, aç/kapat, tercih yaz/oku ve üç PNG geçti.");
            window.SetPreferences(new(DoubleClickToExpand: true));
            Require(!window.Header.AcceptPointerDown(1) && window.Header.AcceptPointerDown(2)
                && !window.Header.AcceptPointerDown(3), "Kapalı kapsülde çift tıklama kuralı");
            ((IInvokeProvider)headerPeer.GetPattern(PatternInterface.Invoke)).Invoke();
            await window.Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            Require(window.Panel.IsVisible && window.Header.AcceptPointerDown(1),
                "Çift tıklama ayarında erişilebilir açma ve tek tıklama ile kapanma");
            Click(window.Header);
            Require(!window.Panel.IsVisible, "Geniş panel tek tıklamayla kapanır");
            results.Add("Panel tetikleme: Çift tıklama kuralı, erişilebilir tek komut ve kenarda hızlı/dengeli/yavaş bekleme doğrulandı.");
            window.SetPreferences(new(ArtworkAmbience: true, Clock: IdleClockStyle.Dots, ClockWhilePlaying: true));
            window.ApplyPalette(ColorMode.Dark, highContrast: false);
            await window.RefreshAsync();
            window.UpdateLayout();
            Require(window.CompanionClock.IsVisible && window.CompanionClock.Text == "19:42" &&
                window.CompanionClock.ActualWidth > 20 && window.HeaderText.Text == "Kıyı Işıkları", "Aktif medya başlığının yanında saat");
            Require(window.HeaderTrackTime.IsVisible && window.HeaderTrackTime.Text.StartsWith('-')
                && window.HeaderTrackTime.ActualWidth > 20, "Kapalı kapsülde kalan süre");
            CaptureTheme("kiyan-medya-saati.png");
            double savedPosition = (await demoMedia.ReadAsync()).Position;
            await demoMedia.SeekAsync(183);
            await window.RefreshAsync();
            Require(window.HeaderTrackTime.Text is "-0:01" or "-0:02", "Kapalı süre tek okumada güncellenir");
            await demoMedia.SeekAsync(savedPosition);
            await window.RefreshAsync();
            window.SetPreferences(new(ArtworkAmbience: true, Clock: IdleClockStyle.Dots, ClockWhilePlaying: true, CompactTrackTime: false));
            window.UpdateLayout();
            Require(!window.HeaderTrackTime.IsVisible, "Kalan süre kapatılabilir");
            window.SetPreferences(new(ArtworkAmbience: true, Clock: IdleClockStyle.Dots, ClockWhilePlaying: true));
            var image = new DrawingGroup();
            image.Children.Add(new GeometryDrawing(Brushes.DarkSlateBlue, null, new RectangleGeometry(new Rect(0, 0, 128, 128))));
            image.Children.Add(new GeometryDrawing(Brushes.Orchid, null, new EllipseGeometry(new Point(82, 66), 56, 50)));
            image.Children.Add(new GeometryDrawing(Brushes.LightSalmon, null, new EllipseGeometry(new Point(40, 50), 23, 23)));
            demoMedia.DemoArtwork = new DrawingImage(image);
            Click(window.Header);
            await window.RefreshAsync();
            window.UpdateLayout();
            Require(window.ArtWash.IsVisible && window.ArtWash.Opacity < .2 && window.Cover.IsVisible &&
                (window.ArtWash.Background as ImageBrush)?.ImageSource == demoMedia.DemoArtwork,
                "Kapak arka planı görünür");
            Require(window.WashViewport.Clip is { } washClip && !washClip.FillContains(new Point(1, 1)) &&
                washClip.FillContains(new Point(40, 40)), "Kapak arka planı yuvarlak köşelerden taşmaz");
            CaptureTheme("kiyan-album-arka-plani.png");
            var glow = window.OpenPlayer.Effect;
            window.UpdateWideExtras();
            Require(glow != null && ReferenceEquals(glow, window.OpenPlayer.Effect), "Kapak parıltısı her saniye yeniden üretilmez");
            var mintAccent = OverlayPalette.Create(ColorMode.Dark, AccentChoice.Mint, SystemParameters.HighContrast).Accent;
            window.SetPreferences(window.Preferences with { Accent = AccentChoice.Artwork });
            var coverTone = ArtworkAccent.Sample(demoMedia.DemoArtwork);
            Require(coverTone is not null && ArtworkAccent.Sample(demoMedia.DemoArtwork) == coverTone
                && ((SolidColorBrush)window.Resources["Accent"]).Color ==
                    OverlayPalette.Create(ColorMode.Dark, AccentChoice.Artwork, SystemParameters.HighContrast, artworkAccent: coverTone).Accent,
                "Albüm kapağı vurgusu kapaktan alınır ve önbellekten okunur");
            // Gerçek parça değişiminde kapak ve başlık yumuşak belirir; azaltılmış harekette animasyon olmaz.
            motion = true;
            await demoMedia.SendAsync(MediaAction.Next);
            await window.RefreshAsync();
            Require(window.TitleBlock.HasAnimatedProperties && !window.Cover.HasAnimatedProperties && window.HeaderText.HasAnimatedProperties,
                "Aynı kapakta yalnız başlık geçişi");
            var originalCover = demoMedia.DemoArtwork;
            demoMedia.DemoArtwork = new DrawingImage(image);
            await demoMedia.SendAsync(MediaAction.Next);
            await window.RefreshAsync();
            Require(window.Cover.HasAnimatedProperties && window.TitleBlock.HasAnimatedProperties,
                "Yeni kapak ve başlık birlikte belirir");
            demoMedia.DemoArtwork = null;
            await demoMedia.SendAsync(MediaAction.Next);
            await window.RefreshAsync();
            await demoMedia.SendAsync(MediaAction.Next);
            await window.RefreshAsync();
            Require(window.Cover.Fill is null && !window.Cover.HasAnimatedProperties &&
                window.TrackTitle.Text == "Cam Dalga", "Hızlı geçişte eski kapak ve animasyonu temizlenir");
            await Task.Delay(3200);
            demoMedia.DemoArtwork = originalCover;
            await window.RefreshAsync();
            Require(window.TitleBlock.Opacity == 1 && window.Cover.HasAnimatedProperties &&
                window.Cover.Fill is ImageBrush latest && latest.ImageSource == originalCover &&
                window.TrackTitle.Text == "Cam Dalga", "Üç saniyeden geç gelen kapak yalnız resmi canlandırır");
            await demoMedia.SendAsync(MediaAction.Next);
            await window.RefreshAsync();
            await demoMedia.SendAsync(MediaAction.Previous);
            motion = false;
            window.ApplyMotionSettings();
            Require(!window.TitleBlock.HasAnimatedProperties && !window.Cover.HasAnimatedProperties
                && window.TitleBlock.Opacity == 1 && !window.Panel.HasAnimatedProperties,
                "Hareket kapatılınca geçişler hemen tamamlanır");
            await demoMedia.SendAsync(MediaAction.Previous);
            await window.RefreshAsync();
            Require(!window.TitleBlock.HasAnimatedProperties && !window.Cover.HasAnimatedProperties && window.TitleBlock.Opacity == 1
                && window.TrackTitle.Text == "Kıyı Işıkları", "Azaltılmış harekette parça geçişi anında");
            window.ApplyPalette(ColorMode.Dark, highContrast: true);
            Require(!window.ArtWash.IsVisible && window.Cover.IsVisible && window.OpenPlayer.Effect is null, "Yüksek kontrastta arka plan kapanır");
            Require(((SolidColorBrush)window.Resources["Accent"]).Color == SystemColors.HighlightColor,
                "Yüksek kontrastta kapak vurgusu yerine sistem rengi");
            window.ApplyPalette(ColorMode.Dark, highContrast: false);
            demoMedia.HasSession = false;
            await window.RefreshAsync();
            Require(!window.ArtWash.IsVisible && !window.Cover.IsVisible, "Oturum bittiğinde kapak temizlenir");
            window.UpdateLayout();
            Require(!window.WideIsland || window.IdleDash.IsVisible && window.DashClock.Text == "12:00",
                "Müzik yokken geniş adada saat, pil, pano ve hızlı başlat panosu");
            CaptureTheme("kiyan-bos-pano.png");
            bool Reachable(FrameworkElement button) => button.IsVisible && window.MediaPane.InputHitTest(
                button.TranslatePoint(new(button.ActualWidth / 2, button.ActualHeight / 2), window.MediaPane)) is DependencyObject hit
                && (hit == button || button.IsAncestorOf(hit));
            if (window.WideIsland)
            {
                Require(Reachable(window.Options) && Reachable(window.VolumeButton) && Reachable(window.PinPanel) && Reachable(window.MoreButton)
                    && !window.PlaybackGroup.IsVisible, "Müzik yokken ayarlar, ses, sabitle ve diğer düğmeleri tıklanabilir");
                Click(window.VolumeButton);
                window.UpdateLayout();
                Require(Reachable(window.Options) && Reachable(window.Mute), "Müzik yokken ses denetimi panonun üstünde açılır, ayarları örtmez");
                CaptureTheme("kiyan-bos-pano-ses.png");
                Click(window.VolumeButton);
                Click(window.DashTimer);
                Require(window.TimerPane.IsVisible, "Panodaki saat Zaman sekmesini açar");
                Click(window.MediaTab);
                window.UpdateLayout();
                Require(window.IdleDash.IsVisible && Reachable(window.Options), "Medya sekmesine dönünce pano ve ayarlar düğmesi yerinde");
                var dashBefore = window.Preferences;
                var savedSlots = Enumerable.Range(0, 10).Select(window.ShortcutPath).ToArray();
                foreach (bool capture in new[] { true, false })
                {
                    window.SetPreferences(window.Preferences with { CaptureClipboard = capture, LaunchSlots = 10 });
                    for (int slot = 0; slot < 10; slot++) window.UpdateShortcut(slot, savedSlots[slot] ?? Environment.GetFolderPath(Environment.SpecialFolder.Windows));
                    await window.RefreshAsync();
                    window.UpdateLayout();
                    var last = (FrameworkElement)window.DashLaunch.ItemContainerGenerator.ContainerFromIndex(window.DashLaunch.Items.Count - 1);
                    Require(Reachable(last), "Panoda son kısayol da görünür ve tıklanabilir");
                    CaptureTheme(capture ? "kiyan-bos-pano-on-yuva.png" : "kiyan-bos-pano-kayitsiz.png");
                }
                for (int slot = 0; slot < 10; slot++) window.UpdateShortcut(slot, savedSlots[slot]);
                window.SetPreferences(dashBefore);
                await window.RefreshAsync();
            }
            window.ShowRadarMessage("Deneme");
            Require(window.RadarResult.IsVisible && !window.IdleDash.IsVisible && (!window.WideIsland || Reachable(window.Options) && window.PlaybackGroup.IsVisible),
                "Oturum yokken pano radar sonucunu örtmez");
            window.ShowRadarMessage(null);
            Require(window.IdleDash.IsVisible, "Radar kapanınca boşta panosu geri gelir");
            Require(SystemParameters.HighContrast || ((SolidColorBrush)window.Resources["Accent"]).Color == mintAccent,
                "Kapak yokken albüm vurgusu Nane'ye döner");
            window.SetPreferences(window.Preferences with { Accent = AccentChoice.Mint });
            Click(window.Header);
            window.UpdateLayout();
            Require(window.HeaderClock.IsVisible && window.HeaderClock.Text == "19:42" &&
                !window.HeaderText.IsVisible && !window.CompanionClock.IsVisible
                && AutomationProperties.GetHelpText(window.Header) == "Saat 19:42", "Erişilebilir noktalı boşta saat");
            CaptureTheme("kiyan-noktali-saat.png");
            clockTime = clockTime.AddMinutes(1);
            window.SetPreferences(new(Clock: IdleClockStyle.Bold));
            window.UpdateLayout();
            Require(window.HeaderText.IsVisible && window.HeaderText.Text == "19:43" && !window.HeaderClock.IsVisible,
                "Büyük saatte yerel dakika güncellenir");
            CaptureTheme("kiyan-buyuk-saat.png");
            window.SetPreferences(new(Clock: IdleClockStyle.Bold, IdleInfo: IdleWidget.Cpu));
            window.UpdateLayout();
            Require(window.HeaderText.Text.StartsWith("CPU", StringComparison.Ordinal), "Boştaki işlemci bileşeni");
            window.SetPreferences(new(Clock: IdleClockStyle.Bold, IdleInfo: IdleWidget.Battery));
            window.UpdateLayout();
            Require(window.HeaderText.Text.Contains('%') || window.HeaderText.Text == "Pil yok · AC güç", "Boştaki pil bileşeni");
            CaptureTheme("kiyan-bosta-pil.png");
            window.SetMicrophoneMuted(true);
            window.ClearNotice();
            window.ApplyDeviceUse(new(true, false, "Discord", null), announce: true);
            Require(window.NoticeVisible, "Mikrofon bildirimi görünür");
            Click(window.Header);
            Require(window.MicrophoneMuted == true && AutomationProperties.GetName(window.MicButton) == "Mikrofonu aç",
                "Sessize al bildirimi kapalı mikrofonu açmaz");
            window.SetMicrophoneMuted(false);
            window.ClearNotice();
            window.ApplyDeviceUse(new(false, false, null, null), announce: false);
            window.ApplyDeviceUse(new(true, false, "Discord", null), announce: true);
            Click(window.Header);
            Require(window.MicrophoneMuted == true, "Açık mikrofon bildirimden sessize alınır");
            window.SetMicrophoneMuted(false);
            window.ClearNotice();
            window.ApplyDeviceUse(new(true, false, "Discord", null), announce: false);
            window.UpdateLayout();
            Require(window.MicDot.IsVisible && !window.CamDot.IsVisible && (window.MicDot.ToolTip as string)?.EndsWith("Discord") == true,
                "Mikrofon kullanım noktası");
            window.ApplyDeviceUse(new(false, true, null, "Kamera"), announce: false);
            Require(!window.MicDot.IsVisible && window.CamDot.Visibility == Visibility.Visible, "Kamera kullanım noktası");
            window.ApplyDeviceUse(new(false, false, null, null), announce: false);
            Require(ClipEntry.FromText("#95E1C8")!.ColorText == "rgb(149, 225, 200) · hsl(160, 56%, 73%)"
                && ClipEntry.FromText("#95E1C8")!.Thumbnail?.PixelWidth == 16, "Renk kaydı RGB/HSL ve renk örneği");
            Require(CapsuleWindow.QrImage("https://example.org/kiyan").PixelWidth > 100, "Bağlantı için QR kodu");
            // Etkinlikler: boşta başlık satırını kullanır, medya varken yanda çip olur.
            var latencyWatch = new NetworkWatch();
            foreach (int ms in new[] { 220, 10, 210 }) latencyWatch.RecordGateway("A", ms);
            Require(latencyWatch.RecentLatency == 210, "Gecikme ortancası tek sıçramaya dayanıklı");
            latencyWatch.RecordGateway("B", 8);
            Require(latencyWatch.RecentLatency is null && latencyWatch.History.Count == 1, "Ağ geçidi değişince eski uyarı taşınmaz");
            latencyWatch.RecordGateway("B", null);
            Require(latencyWatch.GatewayMs is null && latencyWatch.History.Count == 0, "Ölçüm yoksa eski gecikme gösterilmez");
            latencyWatch.RecordGateway("B", 9);
            latencyWatch.Reset();
            Require(latencyWatch.Gateway is null && latencyWatch.GatewayMs is null && latencyWatch.History.Count == 0,
                "Ağ izleme kapatılınca örnekler temizlenir");
            window.ApplyNetwork(internetOk: true, latency: 220);
            window.UpdateLayout();
            Require(window.TopActivity is { Id: "network", Tone: ActivityTone.Warning } && window.HeaderText.Text.Contains("220 ms"),
                "Boşta ağ gecikmesi etkinliği başlıkta");
            window.ApplySteamJob(new("1", "Deneme Oyunu", 3L << 30, 6L << 30, true));
            Require(window.Activities.Count == 2 && window.TopActivity?.Id == "network", "İki etkinlik ve öncelik");
            var firstActivityChip = window.ActivityStrip.Children[0];
            window.RefreshTimer();
            Require(ReferenceEquals(firstActivityChip, window.ActivityStrip.Children[0])
                && AutomationProperties.GetName(firstActivityChip).Contains("220 ms"),
                "Saat yenilenirken canlı etkinlik düğümleri korunur");
            window.ApplyNetwork(internetOk: true, latency: 12);
            Require(window.ActivityStrip.Children.Count == 1 && !ReferenceEquals(firstActivityChip, window.ActivityStrip.Children[0]),
                "Öncelik değişince etkinlik şeridi güncellenir");
            window.ClearActivity("steam:1");
            window.ClearNotice();
            Require(window.Activities.Count == 0 && !window.ActivityChip.IsVisible, "Etkinlikler temizlenir");
            int activityClicks = 0;
            for (int priority = 1; priority <= 5; priority++)
                window.SetActivity(new("test-" + priority, Glyphs.Timer, priority.ToString(), $"Test {priority}", priority,
                    Click: () => activityClicks++));
            var allActivities = new ContextMenu();
            window.FillActivityList(allActivities);
            var lastActivity = (MenuItem)allActivities.Items[4];
            Require(window.ActivityStrip.Children.Count == 4 && allActivities.Items.Count == 5
                && AutomationProperties.GetName(lastActivity) == "Test 1", "Etkinlik listesi şeride sığmayan satırı içerir");
            lastActivity.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            for (int index = 1; index <= 5; index++) window.ClearActivity("test-" + index);
            lastActivity.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Require(activityClicks == 1, "Sona eren etkinliğin eski menü eylemi çalışmaz");
            var steamFile = Path.Combine(folder, "appmanifest_1.acf");
            File.WriteAllText(steamFile, "\"AppState\"\n{\n\"appid\"\t\t\"1\"\n\"name\"\t\t\"Deneme\"\n\"StateFlags\"\t\t\"1026\"\n\"BytesToDownload\"\t\t\"1000\"\n\"BytesDownloaded\"\t\t\"250\"\n}");
            Require(SteamWatch.Parse(steamFile) is { Percent: 25, Updating: false, Name: "Deneme" }, "Steam appmanifest okuma");
            // Bekleyen ama başlamamış güncelleme (StateFlags 6: kurulu + güncelleme gerekli) etkinlik sayılmaz.
            File.WriteAllText(steamFile, "\"AppState\"\n{\n\"appid\"\t\t\"1\"\n\"name\"\t\t\"Deneme\"\n\"StateFlags\"\t\t\"6\"\n\"BytesToDownload\"\t\t\"1000\"\n\"BytesDownloaded\"\t\t\"0\"\n}");
            Require(SteamWatch.Parse(steamFile) is null, "Steam bekleyen güncelleme %0'da takılmaz");
            // İndirme sürerken ilerleme indirilen bayta göre (250/500 = %50), indirme bitince diske yazmaya göre (300/1000).
            File.WriteAllText(steamFile, "\"AppState\"\n{\n\"appid\"\t\t\"1\"\n\"name\"\t\t\"Deneme\"\n\"StateFlags\"\t\t\"1030\"\n\"BytesToDownload\"\t\t\"500\"\n\"BytesDownloaded\"\t\t\"250\"\n\"BytesToStage\"\t\t\"1000\"\n\"BytesStaged\"\t\t\"100\"\n}");
            Require(SteamWatch.Parse(steamFile) is { Percent: 50, Updating: true }, "Steam indirme ilerlemesi");
            File.WriteAllText(steamFile, "\"AppState\"\n{\n\"appid\"\t\t\"1\"\n\"name\"\t\t\"Deneme\"\n\"StateFlags\"\t\t\"1030\"\n\"BytesToDownload\"\t\t\"500\"\n\"BytesDownloaded\"\t\t\"500\"\n\"BytesToStage\"\t\t\"1000\"\n\"BytesStaged\"\t\t\"300\"\n}");
            Require(SteamWatch.Parse(steamFile) is { Percent: 30 }, "Steam diske yazma ilerlemesi");
            var secondLibrary = Directory.CreateDirectory(Path.Combine(folder, "steam-copy")).FullName;
            var otherManifest = Path.Combine(secondLibrary, "appmanifest_1.acf");
            File.SetLastWriteTimeUtc(steamFile, DateTime.UtcNow.AddMinutes(-5));
            void SteamState(int state) => File.WriteAllText(otherManifest, $"\"appid\" \"1\" \"StateFlags\" \"{state}\" \"name\" \"Yeni\"");
            SteamState(1030);
            var duplicate = SteamWatch.Scan([secondLibrary, folder]);
            Require(duplicate.Active.Count == 1 && duplicate.Active["1"].Name == "Yeni", "Steam taşınan oyunu bir kez gösterir");
            SteamState(512);
            var paused = SteamWatch.Scan([folder, secondLibrary]);
            Require(paused.Active.Count == 0 && paused.Installed.Count == 0, "Duraklatılan indirme bitmiş sayılmaz");
            SteamState(4);
            Require(SteamWatch.Scan([folder, secondLibrary]).Installed.Contains("1"), "Steam kurulumu doğrular");
            File.WriteAllText(otherManifest, "eksik");
            var broken = SteamWatch.Scan([folder, secondLibrary]);
            Require(broken.Active.Count == 0 && broken.Installed.Count == 0, "Eksik dosya önceki işi canlandırmaz");
            var removable = new CapsuleWindow.RemovableVolume(@"T:\", "Test", "volume-A");
            Require(removable.Matches("VOLUME-a") && !removable.Matches(null) && !removable.Matches("volume-B"),
                "Sürücü harfi yeniden atandığında eski menü başka birimi çıkarmaz");
            Require(UsbDeviceWatcher.InstanceFromPath(@"\\?\USB#VID_2DC8&PID_3016#74FA23A084#{a5dcbf10-6530-11d2-901f-00c04fb951ed}") == @"USB\VID_2DC8&PID_3016\74FA23A084"
                && UsbDeviceWatcher.GamepadMaker(@"USB\VID_2DC8&PID_3016\74FA23A084") == "8BitDo kumanda" && UsbDeviceWatcher.GamepadMaker(@"USB\VID_046D&PID_C52B\1") is null,
                "USB cihaz yolu ve kumanda üreticisi");
            Require(NvidiaCaptureWatch.IsReplay(@"C:\v\Oyun\Oyun 2026.12.09 - 21.30.12.01.DVR.mp4")
                && !NvidiaCaptureWatch.IsReplay(@"C:\v\Oyun\Oyun 2026.12.09 - 21.30.12.01.mp4"), "NVIDIA anlık tekrar adı");
            var previousDownload = new CapsuleWindow.DownloadSample(100_000_000, 500);
            var unchanged = previousDownload.Next(previousDownload.Size, 60_500);
            Require(!unchanged.IsStale && unchanged.Next(unchanged.Size, 120_500).IsStale
                && !unchanged.Next(unchanged.Size + 1, 120_500).IsStale,
                "İlerlemeyen geçici dosya iki dakika sonra gizlenir, büyüyen dosya izlenir");
            Require(new CapsuleWindow.DownloadSample(102_000_000, 2500).BytesPerSecond(previousDownload) == 1_000_000
                && new CapsuleWindow.DownloadSample(100, 2500).BytesPerSecond(previousDownload) == 0
                && new CapsuleWindow.DownloadSample(100_001_000, 500).BytesPerSecond(previousDownload) == 0,
                "İndirme hızında önceki boyut, yeniden başlatma ve eşzamanlı ölçüm");
            var piOutput = "jellyfin|Up 3 days (healthy)\nradarr|Exited (1) 2 minutes ago\neski|Exited (0) 3 months ago\nbot|Up 2 days (unhealthy)\nFAILED:1";
            CapsuleWindow.WatchTarget? watch = null;
            CapsuleWindow.WatchTarget.Change(ref watch, "örnek");
            var oldWatch = watch!;
            oldWatch.Busy = true;
            Require(!CapsuleWindow.WatchTarget.Change(ref watch, "örnek") && watch == oldWatch,
                "Aynı hedef yenilemede korunur");
            CapsuleWindow.WatchTarget.Change(ref watch, null);
            CapsuleWindow.WatchTarget.Change(ref watch, "örnek");
            Require(watch is { Busy: false } && watch != oldWatch, "Yeniden açılan izleme eski yanıtı kabul etmez");
            var pi = PiHealth.Parse(piOutput, new HashSet<string> { "jellyfin", "radarr", "bot" });
            Require(pi.Reachable && pi.Running == 2 && pi.Problems.Count == 3 && !pi.Problems.Any(p => p.StartsWith("eski")),
                "Pi sağlığı: duran, sağlıksız ve systemd; eski durdurulmuşlar sayılmaz");
            var trayFile = ClipEntry.FromFile(Environment.ProcessPath!);
            Require(trayFile is { Kind: ClipKind.File, Valid: true } && trayFile.Preview == Path.GetFileName(Environment.ProcessPath)
                && WindowsClipboard.ToDataObject(trayFile).GetFileDropList().Count == 1 && ClipEntry.FromFile(@"C:\yok\yok.txt") is null,
                "Dosya Tepsisi kaydı ve sürükleme verisi");
            window.ApplyFocusState(6);
            Require(window.Activities.Any(a => a.Id == "focus"), "Rahatsız Etmeyin etkinliği");
            window.ApplyFocusState(5);
            window.ClearNotice();
            Require(!window.Activities.Any(a => a.Id == "focus"), "Rahatsız Etmeyin kapanınca etkinlik kalkar");
            var unitReport = PiHealth.Parse("jellyfin|Up 3 days\nUNIT|acilis-radari.service|Açılış Radarı veri hattı|3\nFAILED:1", new HashSet<string>());
            Require(unitReport.Problems.Count == 1 && unitReport.Problems[0] == "acilis-radari · Açılış Radarı veri hattı · çıkış 3",
                "Pi: başarısız birimin adı, açıklaması ve çıkış kodu");
            Require(NvidiaLogWatch.Parse("[..][R] DVR Active = true") == NvidiaEvent.ReplayOn
                && NvidiaLogWatch.Parse("[..][R] DVR Active = false") == NvidiaEvent.ReplayOff
                && NvidiaLogWatch.Parse("CaptureSessionControl: IN pArgs[0X7] hSession(0X1) cmd: (START_MANUAL) controller: (OSCUI)") == NvidiaEvent.RecordStart
                && NvidiaLogWatch.Parse("cmd: (STOP_AND_SAVE_MANUAL) controller: (OSCUI)") == NvidiaEvent.RecordStop
                && NvidiaLogWatch.Parse("cmd: (IR_SAVE) controller: (OSCUI)") == NvidiaEvent.ReplaySaved
                && NvidiaLogWatch.Parse("başka satır") is null, "NVIDIA günlüğü: anlık tekrar, kayıt, kaydetme");
            var nvFile = Path.Combine(fixtures, "capture.log");
            File.WriteAllText(nvFile, "hSession(0X12) cmd: (START_MANUAL)\nCServerImpl::DestroyCaptureSession: IN hSession(0X123)\n");
            var watcher = new NvidiaLogWatch();
            watcher.Poll(nvFile);
            Require(watcher.Recording, "Başka oturum kapanınca manuel kayıt korunur");
            File.AppendAllText(nvFile, "NVFBC_ERROR_PROTECTED_CONTENT\nCServerImpl::DestroyCaptureSession: IN pArgs[0X7] hSession(0X12)\n");
            var fresh = new NvidiaLogWatch();
            Require(fresh.Poll(nvFile).Count == 0, "Eski hatalar açılışta tekrar bildirilmez");
            Require(watcher.Poll(nvFile).SequenceEqual(new[] { NvidiaEvent.ProtectedContent, NvidiaEvent.RecordStop }) && !watcher.Recording && !fresh.Recording,
                "Hata ile kapanan kayıt canlı izleme ve yeniden açılışta temizlenir");
            File.AppendAllText(nvFile, "hSession(0X13) cmd: (START_MANUAL)\nCServerImpl::DestroyCapt");
            watcher.Poll(nvFile);
            File.AppendAllText(nvFile, "ureSession: IN hSession(0X13)\n");
            Require(watcher.Poll(nvFile).Contains(NvidiaEvent.Interrupted) && !watcher.Recording,
                "İki okumaya bölünen kapanış algılanır, eski hata sonraki kayda taşınmaz");
            string captureLog = Path.Combine(folder, "capture-test.log");
            var captureWatch = new NvidiaLogWatch();
            File.WriteAllText(captureLog, "DVR Active = true\n");
            Require(captureWatch.Poll(captureLog).Count == 0 && captureWatch.ReplayActive, "Başlangıçta eski olay bildirilmez");
            File.AppendAllText(captureLog, "cmd: (START_");
            Require(captureWatch.Poll(captureLog).Count == 0, "Yarım komut bekler");
            File.AppendAllText(captureLog, "MANUAL)\r\n");
            Require(captureWatch.Poll(captureLog) is [NvidiaEvent.RecordStart] && captureWatch.Recording
                && captureWatch.Poll(captureLog).Count == 0, "Bölünen kayıt tek kez algılanır");
            File.WriteAllText(captureLog, "yeni\n");
            Require(captureWatch.Poll(captureLog).Count == 0 && !captureWatch.Recording && !captureWatch.ReplayActive,
                "Günlük sıfırlandığında eski kayıt temizlenir");
            window.ShowNvidiaState(false, true, 0);
            window.ShowNvidiaState(false, true, 3_661_000);
            Require(window.Activities.Any(a => a.Id == "capture" && a.Short == "● 1:01:01"), "Kayıt süresi saat başında sıfırlanmaz");
            window.ShowNvidiaState(replay: true, recording: false);
            Require(window.Activities.Any(a => a.Id == "replay"), "Anlık tekrar açık etkinliği");
            window.ShowNvidiaState(replay: false, recording: false);
            Require(SleepyTokenReport.Summary("# Kiyan gece çalışması\n\nKaynak: e763f3b") == "Kiyan gece çalışması", "sleepytoken rapor özeti");
            window.SetPreferences(new(Clock: IdleClockStyle.Bold));
            window.UpdateLayout();
            results.Add("Görünüm: Sentetik albüm arka planı, yüksek kontrast, kapak temizliği, etkin medya yanında saat ve kalan süre, büyük ve noktalı saat, işlemci ve pil bileşeni geçti.");
            window.SetPreferences(new(Edge: DockEdge.Bottom, Shape: TopShape.Notch, TopOffset: -25, BottomOffset: 35,
                Clock: IdleClockStyle.Bold));
            window.UpdateLayout();
            Require(window.Width == DockLayout.TopWidth && window.Height == DockLayout.CapsuleHeight && window.WideHeader.IsVisible &&
                !window.NotchAccent.IsVisible && window.HeaderText.Text == "19:43", "Alt yerleşimde kapsül ve saat");
            var offsetMenu = window.BuildOffsetMenu(new ContextMenu());
            var offsetControls = (StackPanel)((MenuItem)offsetMenu.Items[0]).Header;
            var offset = (Slider)offsetControls.Children[1];
            Require(offsetMenu.IsEnabled && offset.Value == 35 && AutomationProperties.GetName(offset) == "Kiyan yatay konumu",
                "Alt yerleşim yatay konum kaydırıcısı");
            offset.Value = -75;
            Require(window.HorizontalOffset == -75, "Yatay konum kaydırıcısı canlı günceller");
            window.SetPreferences(new(Edge: DockEdge.Left));
            Require(!window.BuildOffsetMenu(new ContextMenu()).IsEnabled, "Yan kenarda yatay ayar devre dışı");
            results.Add("Alt kenar ve yatay konum: İki monitör geometrisi, alt çubuk için ayrılan alan, salt okunur appbar sorgusu, kaydırıcı ve bağımsız tercihler geçti.");
            window.SetPreferences(new(Shape: TopShape.Notch, DoubleClickThinLine: true));
            window.UpdateLayout();
            Require(window.EmptyHeaderSpace.IsVisible && window.EmptyHeaderSpace.ActualWidth == 32 &&
                !window.Header.HandleLayoutClick(blank: false, clickCount: 2), "Şerit hareketi yalnızca boş alandan başlar");
            Require(window.Header.HandleLayoutClick(blank: true, clickCount: 1) && window.NotchAccent.IsVisible,
                "Boş alanda tek tıklama biçimi değiştirmez");
            window.Header.HandleLayoutClick(blank: true, clickCount: 2);
            window.UpdateLayout();
            Require(window.Width == 148 && window.Height == 24 && window.ThinHeader.IsVisible && !window.WideHeader.IsVisible
                && ((SolidColorBrush)window.Shell.Background).Color == Colors.Transparent &&
                AutomationProperties.GetHelpText(window.Header) == "İnce şerit", "Erişilebilir, saydam ince şerit");
            CaptureTheme("kiyan-ince-serit.png");
            Click(window.Header);
            Require(window.Panel.IsVisible && window.Width == window.ExpectedExpandedWidth && !window.ThinHeader.IsVisible,
                "İnce şeritten tam panel açılır");
            Click(window.Header);
            Require(window.ThinHeader.IsVisible, "Panel kapanınca şeride döner");
            window.Header.HandleLayoutClick(blank: true, clickCount: 2);
            Require(window.NotchAccent.IsVisible && window.Width == DockLayout.TopWidth && window.Height == DockLayout.NotchHeight,
                "Önceki çentik biçimine geri döner");
            window.SetPreferences(new(Edge: DockEdge.Bottom, ThinLine: true, DoubleClickThinLine: true, BottomOffset: 75));
            Require(window.ThinHeader.IsVisible && window.HorizontalOffset == 75, "Alt şerit yatay ofseti korur");
            window.SetPreferences(new(Edge: DockEdge.Right, ThinLine: true, DoubleClickThinLine: true, LineThickness: 3));
            window.UpdateLayout();
            Require(window.ThinHeader.IsVisible && !window.SideGrip.IsVisible && window.Width == DockLayout.SideLineWidth
                && window.LineBar.ActualWidth == 3 && !window.Header.HandleLayoutClick(blank: true, clickCount: 2),
                "Yan kenarda dikey ince çizgi ve kalınlık");
            CaptureTheme("kiyan-yan-cizgi.png");
            window.SetPreferences(new(Edge: DockEdge.Right));
            Require(window.SideGrip.IsVisible, "Yan kenarda dikey tutamak korunur");
            results.Add("İnce şerit: Üst ve alt kenar, boş alanda çift tıklama, genişletme, eski biçimi geri getirme ve kayıt geçti.");
            demoMedia.HasSession = true;
            demoMedia.DemoArtwork = null;
            window.SetPreferences(new(Tabs: TabAppearance.Icons));
            Click(window.Header);
            Click(window.MediaTab);
            await window.RefreshAsync();
            window.UpdateLayout();
            var mediaTabPeer = new ButtonAutomationPeer(window.MediaTab);
            Require(window.MediaTab.Content is CapsuleWindow.TabVisual { Label: "Medya" } &&
                window.MediaTab.ContentTemplate == window.Resources["WorkspaceTabIcon"] &&
                window.MediaTab.ActualWidth == 32 && mediaTabPeer.GetName() == "Medya",
                "Simge sekmesi çizilir ve erişilebilir adı kalır");
            CaptureTheme("kiyan-simge-sekmeler.png");
            Click(window.TimerTab);
            window.SetPreferences(new(Colors: ColorMode.Light, Tabs: TabAppearance.Dots));
            window.UpdateLayout();
            Require(window.TimerPane.IsVisible &&
                new ButtonAutomationPeer(window.TimerTab).GetItemStatus() == "Seçili" &&
                window.TimerTab.ContentTemplate == window.Resources["WorkspaceTabDot"] &&
                window.TimerTab.ActualWidth == 22, "Noktalı biçim seçili sekmeyi korur");
            CaptureTheme("kiyan-nokta-sekmeler.png");
            Wheel(window.TabStrip, 120);
            Require(window.MediaPane.IsVisible, "Noktalı biçimde tekerlek geçişi");
            window.SetPreferences(new(Tabs: TabAppearance.Labels));
            Require(window.MediaPane.IsVisible && window.MediaTab.Content is "Medya" && double.IsNaN(window.MediaTab.Width),
                "Metinli biçim geri geldi");
            results.Add("Sekme biçimleri: Metin, simge ve nokta; seçili sekme, erişilebilir ad, tekerlek, tercih ve iki PNG geçti.");
            window.SetPreferences(new(Seek: SeekStyle.Wave, Surface: SurfaceStyle.Graphite));
            Click(window.MediaTab);
            window.UpdateLayout();
            Require(window.Timeline.Style == window.Resources["SeekWave"] && window.Source.Content is "Demo" or "Radyo"
                && window.TimeTotal.Text.StartsWith('-'), "Dalgalı ilerleme, kaynak rozeti ve kalan süre");
            CaptureTheme("kiyan-dalga-grafit.png");
            Click(window.VolumeButton);
            window.UpdateLayout();
            Require(window.AudioPane.IsVisible && window.MediaPane.IsVisible, "Ses düğmesi açılır ses denetimini gösterir");
            CaptureTheme("kiyan-ses-acilir.png");
            Click(window.VolumeButton);
            Require(!window.AudioPane.IsVisible, "Ses açılır denetimi kapanır");
            window.SetPreferences(new());
            var settingsPage = new SettingsWindow(new SettingsHost(window))
            {
                ShowActivated = false, WindowStartupLocation = WindowStartupLocation.Manual, Left = -20000, Top = -20000
            };
            settingsPage.Show();
            foreach (var (id, file) in new[] { ("position", "kiyan-ayarlar-konum.png"), ("appearance", "kiyan-ayarlar-gorunum.png"),
                ("interaction", "kiyan-ayarlar-etkilesim.png"), ("monitors", null), ("tabs", null), ("clock", null),
                ("clipboard", null), ("launch", null), ("about", null) })
            {
                settingsPage.ShowPage(id);
                settingsPage.UpdateLayout();
                await Task.Delay(40);
                if (file is null) continue;
                var shot = new RenderTargetBitmap((int)settingsPage.ActualWidth, (int)settingsPage.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                shot.Render((Visual)settingsPage.Content);
                var png = new PngBitmapEncoder();
                png.Frames.Add(BitmapFrame.Create(shot));
                using var output = File.Create(Path.Combine(folder, file));
                png.Save(output);
            }
            settingsPage.Close();
            results.Add("Ayarlar penceresi: Dokuz sayfa oluşturuldu, üç PNG kaydedildi; dalgalı ilerleme, kaynak rozeti, kalan süre ve ses açılır denetimi geçti.");
            if (window.Panel.IsVisible) Click(window.Header);
            window.SetPreferences(new(ThinLine: true, VolumeOsd: true));
            window.UpdateLayout();
            Require(window.Width == 148 && window.ThinHeader.IsVisible, "Bildirim öncesi ince çizgi");
            window.ShowNotice(Glyphs.Speaker, "Ses  %40", 40);
            window.UpdateLayout();
            Require(window.NoticeVisible && window.Width == DockLayout.NoticeWidth && window.HeaderText.Text == "Ses  %40"
                && window.NoticeMeter.IsVisible && window.NoticeMeter.Value == 40 && window.WideHeader.IsVisible,
                "Ses göstergesi ince çizgiden kapsüle açılır");
            CaptureTheme("kiyan-ses-gostergesi.png");
            window.ShowNotice(Glyphs.Headphones, "Bağlandı · Kulaklık", milliseconds: 3000);
            window.UpdateLayout();
            Require(window.HeaderText.Text == "Bağlandı · Kulaklık" && !window.NoticeMeter.IsVisible, "Kulaklık bildirimi");
            CaptureTheme("kiyan-kulaklik-bildirimi.png");
            window.ClearNotice();
            window.UpdateLayout();
            Require(!window.NoticeVisible && window.Width == 148 && window.ThinHeader.IsVisible, "Bildirim bitince ince çizgiye döner");
            window.SetPreferences(new(Edge: DockEdge.Left));
            window.ShowNotice(Glyphs.Speaker, "Ses  %10", 10);
            window.UpdateLayout();
            Require(window.Width == DockLayout.TopWidth && !window.SideGrip.IsVisible, "Yan kenarda bildirim kapsülü");
            window.ClearNotice();
            window.UpdateLayout();
            Require(window.SideGrip.IsVisible && window.Width == 44, "Yan kenarda tutamağa döner");
            Require(CapsuleWindow.FormatTime(90061.8) == "25:01:01" && CapsuleWindow.FormatTime(3599.9) == "59:59"
                && CapsuleWindow.FormatTime(double.NaN) == "0:00", "Uzun kayıtlarda toplam saat korunur");
            await CheckLyricCache();
            Require(Lyrics.Parse("[99999999999999:20]Hatalı\n[00:65]Hatalı\n[01:04.25]Doğru") is [{ Seconds: 64.25, Text: "Doğru" }],
                "Bozuk zaman damgaları geçerli söz satırını engellemez");
            LyricLine[] repeated = [new(1, "A"), new(1, "B"), new(3, " "), new(5, "C")];
            Require(Lyrics.At(repeated, .84) is null && Lyrics.At(repeated, .85) == "B"
                && Lyrics.Next(repeated, .85) == "C" && Lyrics.Next(repeated, 5) is null
                && Lyrics.At(repeated, 5) == "C" && Lyrics.Next(repeated, 0) == "A"
                && Lyrics.At([], 0) is null && Lyrics.Next([], 0) is null,
                "Söz araması eşit damga, boş satır ve geriye sarmada sınırları korur");
            var lrc = Lyrics.Parse("[00:01.00]Birinci satır\n[00:05.50]İkinci satır\n[00:09.00][00:12.00]Nakarat\n");
            Require(lrc.Count == 4 && Lyrics.At(lrc, 0.5) is null && Lyrics.At(lrc, 6) == "İkinci satır"
                && Lyrics.At(lrc, 13) == "Nakarat", "LRC zaman damgaları çözülür");
            window.SetPreferences(new(Lyrics: true, LyricsCompact: true));
            window.UseLyrics(lrc, 5.6, playing: false);
            window.UpdateLayout();
            Require(window.CurrentLyric == "İkinci satır" && window.LyricText.Text == "İkinci satır"
                && window.HeaderText.Text == "İkinci satır", "Senkron söz panelde ve küçük adada");
            Click(window.Header);
            window.UpdateLayout();
            CaptureTheme("kiyan-sarki-sozu.png");
            string originalTitle = window.TrackTitle.Text;
            string originalArtist = window.TrackDetail.Text;
            window.TrackTitle.Text = "Gece Yarısından Sonra İstanbul'da Bir Yolculuk (Uzun Konser Kaydı)";
            window.TrackDetail.Text = "Kıyı Orkestrası ve Konuk Müzisyenler";
            var longLyrics = Lyrics.Parse("[00:01.00]Gecenin ışıkları kıyıya doğru uzanır\n[00:04.00]Dalgalar usulca kıyıya yaklaşır");
            window.UseLyrics(longLyrics, 1.2, playing: false);
            window.UpdateWideExtras();
            await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            window.UpdateLayout();
            CaptureTheme("uzun-baslik.png");
            Require(window.LyricViewport.ActualWidth >= 130 + Math.Max(0, window.Width - 720) * .5 && window.LyricNext.IsVisible
                && window.TrackTitle.ActualWidth <= 222 && window.Width <= 920,
                $"Uzun başlıkta söz alanı korunur ({window.LyricViewport.ActualWidth}, {window.Width})");
            Require(CapsuleWindow.LyricsWidth(500, 760) == 760 && CapsuleWindow.LyricsWidth(500, 1400) == 920
                && CapsuleWindow.LyricsWidth(86, 1400) == 720, "Söz alanı ekran genişliğiyle sınırlanır");
            window.TrackTitle.Text = originalTitle;
            window.TrackDetail.Text = originalArtist;
            window.UseLyrics(lrc, 5.6, playing: false);
            window.UpdateWideExtras();
            window.UpdateLayout();
            motion = true;
            window.UseLyrics(lrc, 9.05, playing: true);
            Require(window.LyricOffset.HasAnimatedProperties && window.LyricOutgoing.Text == "İkinci satır"
                && window.LyricText.Text == "Nakarat" && window.LyricNext.Text == "Nakarat",
                "Etkin satır yukarı akarken sonraki nakarat görünür");
            window.UseLyrics(lrc, 12.05, playing: true);
            Require(window.LyricOffset.HasAnimatedProperties && window.LyricNext.Text == "",
                "Aynı söz farklı zamanda yeniden akar");
            motion = false;
            window.ApplyMotionSettings();
            Require(!window.LyricOffset.HasAnimatedProperties && window.LyricOffset.Y == 0
                && window.LyricOutgoing.Text == "", "Azaltılmış hareket söz akışını sonlandırır");
            window.UseLyrics(lrc, 5.6, playing: false);
            window.UseLyrics(lrc, 9.05, playing: true);
            Require(!window.LyricOffset.HasAnimatedProperties, "Hareket kapalıyken söz doğrudan değişir");
            window.ShowRadarMessage("Radar", temporary: false);
            window.UseLyrics(lrc, 9.2, playing: false);
            Require(window.RadarResult.Text == "Radar" && !window.LyricText.IsVisible && !window.LyricNext.IsVisible,
                "Radar açıkken söz ilerlemesi sonucu değiştirmez");
            window.ShowRadarMessage(null);
            Require(window.LyricText.IsVisible && window.LyricText.Text == "Nakarat", "Radardan güncel söze dönülür");
            Click(window.Header);
            demoMedia.HasSession = false;
            await window.RefreshAsync();
            Require(window.LyricLines.Count == 0 && window.CurrentLyric is null && window.LyricText.Text == ""
                && !window.MediaAvailable && !window.TimeMode.IsEnabled && window.TimeTotal.Text == "0:00", "Oturum bittiğinde söz ve süre temizlenir");
            demoMedia.HasSession = true;
            await window.RefreshAsync();
            window.SetPreferences(new());
            foreach (var kind in new[] { PetKind.Cat, PetKind.Dog, PetKind.Robot, PetKind.Bunny })
            {
                var petView = new PetView { Kind = kind, Width = 48, Height = 34, Sleeping = kind == PetKind.Robot, Step = 1 };
                petView.Measure(new Size(48, 34));
                petView.Arrange(new Rect(0, 0, 48, 34));
                var petImage = new RenderTargetBitmap(96, 68, 192, 192, PixelFormats.Pbgra32);
                var backdrop = new DrawingVisual();
                using (var dc = backdrop.RenderOpen()) dc.DrawRectangle(Brushes.Black, null, new Rect(0, 0, 48, 34));
                petImage.Render(backdrop);
                petImage.Render(petView);
                var petPng = new PngBitmapEncoder();
                petPng.Frames.Add(BitmapFrame.Create(petImage));
                using var petFile = File.Create(Path.Combine(folder, $"kiyan-arkadas-{kind.ToString().ToLowerInvariant()}.png"));
                petPng.Save(petFile);
            }
            var nearMidnight = new DateTimeOffset(2026, 12, 12, 23, 59, 0, TimeSpan.FromHours(3));
            Require(DesktopClockWindow.DisplayTick(nearMidnight, false) == DesktopClockWindow.DisplayTick(nearMidnight.AddSeconds(59), false)
                && DesktopClockWindow.DisplayTick(nearMidnight, true) != DesktopClockWindow.DisplayTick(nearMidnight.AddSeconds(1), true)
                && DesktopClockWindow.DisplayTick(nearMidnight, false) != DesktopClockWindow.DisplayTick(nearMidnight.AddMinutes(1), false)
                && DesktopClockWindow.DisplayTick(nearMidnight, false) != DesktopClockWindow.DisplayTick(nearMidnight.ToUniversalTime(), false),
                "Masaüstü saati görünen hassasiyette, gece yarısında ve saat dilimi değişince yenilenir");
            var leftMonitor = new System.Drawing.Rectangle(-1920, 0, 1920, 1040);
            var rightMonitor = new System.Drawing.Rectangle(0, 0, 1920, 1040);
            var savedClock = new System.Drawing.Rectangle(-360, 100, 320, 120);
            Require(DesktopClockWindow.Reachable(savedClock, leftMonitor)
                && !DesktopClockWindow.Reachable(savedClock, rightMonitor)
                && !DesktopClockWindow.Reachable(new(-319, 100, 320, 120), rightMonitor)
                && DesktopClockWindow.Reachable(new(-160, 100, 320, 120), rightMonitor),
                "Saat negatif ekran konumunu korur, erişilemeyen konumları tanır");
            var deskHost = new SettingsHost(window);
            foreach (var style in Enum.GetValues<DeskClockStyle>())
            {
                window.SetPreferences(new(DeskStyle: style, DeskLeft: -20000, DeskTop: -20000));
                var desk = new DesktopClockWindow(deskHost, () => clockTime);
                desk.Show();
                desk.UpdateLayout();
                await Task.Delay(40);
                var deskImage = new RenderTargetBitmap((int)Math.Ceiling(desk.ActualWidth), (int)Math.Ceiling(desk.ActualHeight), 96, 96, PixelFormats.Pbgra32);
                var deskBack = new DrawingVisual();
                using (var dc = deskBack.RenderOpen()) dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0x23, 0x3A, 0x55)), null, new Rect(0, 0, desk.ActualWidth, desk.ActualHeight));
                deskImage.Render(deskBack);
                deskImage.Render((Visual)desk.Content);
                Require(desk.ActualWidth > 60, $"Masaüstü saati çizildi ({style})");
                var deskPng = new PngBitmapEncoder();
                deskPng.Frames.Add(BitmapFrame.Create(deskImage));
                using (var deskFile = File.Create(Path.Combine(folder, $"kiyan-masaustu-saat-{style.ToString().ToLowerInvariant()}.png"))) deskPng.Save(deskFile);
                desk.Close();
            }
            window.ShowNotice(Glyphs.Headphones, "Bağlandı · AirPods · %18", milliseconds: 3000, battery: 18);
            window.UpdateLayout();
            Require(window.NoticeBattery.IsVisible && window.NoticeBattery.Value == 18, "Kulaklık pil halkası");
            CaptureTheme("kiyan-pil-halkasi.png");
            Require(AutomationProperties.GetHelpText(window.Header) == window.HeaderText.Text,
                "Bildirim metni ekran okuyucuda korunur");
            Click(window.Header);
            window.ShowNotice(Glyphs.Headphones, "Gizli", battery: 20);
            Click(window.Header);
            Require(window.NoticeBattery.Visibility == Visibility.Collapsed && !window.NoticeVisible,
                "Panel açılıp kapandığında eski pil halkası görünmez");
            window.ShowNotice(Glyphs.Sun, "Parlaklık  %70", 70);
            window.UpdateLayout();
            Require(!window.NoticeBattery.IsVisible && window.NoticeMeter.Value == 70, "Parlaklık göstergesi");
            CaptureTheme("kiyan-parlaklik.png");
            window.ClearNotice();
            Require(BluetoothBattery.Core("Kulaklık (AirPods Pro) Stereo") == "AirPods Pro" && BluetoothBattery.Core("WH-1000XM4") == "WH-1000XM4",
                "Bluetooth cihaz adı ayıklama");
            Require(!CapsuleWindow.WantsTaskbar(false, true, true) && !CapsuleWindow.WantsTaskbar(true, false, false)
                && CapsuleWindow.WantsTaskbar(true, false, true) && CapsuleWindow.WantsTaskbar(true, true, false),
                "Görev çubuğu yalnız etkin ve istenen ekranlara bağlanır");
            TaskbarWindow.OpenWindow winA = new((IntPtr)10, "A", "demo", null);
            TaskbarWindow.OpenWindow winB = new((IntPtr)20, "B", "demo", null);
            TaskbarWindow.OpenWindow winC = new((IntPtr)30, "C", "demo", null);
            Require(TaskbarWindow.GroupTarget([winC, winA, winB], IntPtr.Zero) == winC
                && TaskbarWindow.GroupTarget([winC, winA, winB], winC.Handle) == winA
                && TaskbarWindow.GroupTarget([winA, winC, winB], winA.Handle) == winB
                && TaskbarWindow.GroupTarget([winB, winA, winC], winB.Handle) == winC
                && TaskbarWindow.GroupTarget([winC], winC.Handle) == winC,
                "Görev çubuğu odak sırası değişse de tüm grup pencerelerine ulaşır");
            var taskButton = new Button();
            Require(TaskbarWindow.UpdateCaption(taskButton, winA, 3, false)
                && !TaskbarWindow.UpdateCaption(taskButton, winA, 3, false)
                && TaskbarWindow.UpdateCaption(taskButton, winA with { Title = "Belge 2" }, 3, false)
                && AutomationProperties.GetName(taskButton) == "Belge 2 (+2)" && taskButton.ToolTip is "Belge 2 (+2)",
                "Pencere değişmeden başlık yenilenince seçilecek belgenin adı güncellenir");
            var chooser = new ContextMenu();
            IntPtr chosenWindow = IntPtr.Zero;
            TaskbarWindow.PopulateChooser(chooser, [winC, winA, winB with { Title = "B_2" }], winC.Handle, item => chosenWindow = item.Handle);
            Require(chooser.Items.Count == 3 && ((MenuItem)chooser.Items[2]).IsChecked
                && AutomationProperties.GetName((MenuItem)chooser.Items[1]) == "B_2", "Pencere listesinde geçerli pencere ve gerçek başlık");
            ((MenuItem)chooser.Items[1]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Require(chosenWindow == winB.Handle, "Grup listesinden doğrudan ikinci pencere seçilir");
            TaskbarWindow.PopulateChooser(chooser, [winA], IntPtr.Zero, _ => { });
            Require(chooser.Items.Count == 1, "Kapanan pencereler listeden çıkar");
            var openWindows = TaskbarWindow.TopWindows();
            Require(openWindows.All(w => w.Handle != IntPtr.Zero && w.Title.Length > 0), "Açık pencere listesi salt okunur okundu");
            window.SetPreferences(new(Taskbar: false, TaskbarMedia: true));
            TaskbarMedia? barTrack = new("Kıyı Işıkları", null, true);
            int barCommands = 0;
            var bar = new TaskbarWindow(new SettingsHost(window), Screen.PrimaryScreen!, () => barTrack, () => barCommands++)
            { Offscreen = true, WindowStartupLocation = WindowStartupLocation.Manual, Left = -20000, Top = -20000 };
            bar.Show();
            var barPlay = bar.MediaButton;
            bar.UpdateMedia(true);
            barTrack = new("Cam Dalga", null, false);
            bar.UpdateMedia(true);
            Click(barPlay);
            Require(ReferenceEquals(barPlay, bar.MediaButton) && barCommands == 1
                && AutomationProperties.GetHelpText(barPlay) == "Cam Dalga" && AutomationProperties.GetName(barPlay) == "Oynat",
                "Görev çubuğunda medya düğmesi yenileme sırasında korunur");
            barTrack = null;
            bar.UpdateMedia(true);
            Click(barPlay);
            Require(barCommands == 1 && barPlay.ToolTip is null, "Kapanan oturuma komut gönderilmez");
            barTrack = new("Kıyı Işıkları", null, true);
            bar.UpdateMedia(true);
            bar.UpdateLayout();
            await Task.Delay(60);
            var barImage = new RenderTargetBitmap((int)Math.Ceiling(bar.ActualWidth), (int)Math.Ceiling(bar.ActualHeight), 96, 96, PixelFormats.Pbgra32);
            barImage.Render((Visual)bar.Content);
            var barPng = new PngBitmapEncoder();
            barPng.Frames.Add(BitmapFrame.Create(barImage));
            using (var barFile = File.Create(Path.Combine(folder, "kiyan-gorev-cubugu.png"))) barPng.Save(barFile);
            Require(bar.ActualWidth > 150, "Görev çubuğu çizildi");
            bar.Close();
            results.Add($"Görev çubuğu ve sistem sinyalleri: {openWindows.Count} açık pencere okundu, çubuk çizildi, pil halkası ve parlaklık göstergesi geçti.");
            window.SetPreferences(new());
            // --- Dynamic Edge ayar eşleşmeleri ---
            var fakeNow = new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
            var fullShelf = new ClipboardShelf(null);
            for (byte index = 0; index < 4; index++)
            {
                var data = new byte[1_200_000];
                data[0] = index;
                var large = new ClipEntry(ClipKind.Image, null, data);
                fullShelf.Add(large);
                fullShelf.TogglePin(large);
            }
            fullShelf.Add(ClipEntry.FromText("sakla")!);
            fullShelf.Add(new ClipEntry(ClipKind.Image, null, new byte[ClipEntry.MaxImage]));
            Require(fullShelf.Entries.Count == 5 && fullShelf.Entries[^1].Text == "sakla",
                "Sabitlerin yanına sığmayan görsel önceki notu silmez");
            fullShelf.Add(new ClipEntry(ClipKind.Image, null, new byte[1_199_999]));
            Require(fullShelf.Entries.Count == 5 && fullShelf.Entries[^1].Png?.Length == 1_199_999,
                "Sığabilen görsel yalnız en eski sabitlenmemiş kaydı çıkarır");
            var retentionShelf = new ClipboardShelf(null) { Clock = () => fakeNow, RetentionDays = 7 };
            retentionShelf.Add(ClipEntry.FromText("eski not")!);
            retentionShelf.Add(ClipEntry.FromText("sabit not")!);
            retentionShelf.TogglePin(retentionShelf.Entries.First(e => e.Text == "sabit not"));
            fakeNow = fakeNow.AddDays(8);
            retentionShelf.Add(ClipEntry.FromText("yeni not")!);
            Require(retentionShelf.Entries.Count == 2 && retentionShelf.Entries[0] is { Text: "sabit not", Pinned: true }
                && retentionShelf.Entries[1].Text == "yeni not" && retentionShelf.Entries[1].MetaLabel.StartsWith("METİN"),
                "Pano saklama süresi sabitlenmemişleri siler, sabitler üstte kalır");
            var logon = new DateTime(2026, 12, 15, 18, 55, 0);
            Require(Startup.WithinLogon(logon, logon.AddSeconds(130)) && !Startup.WithinLogon(logon, logon.AddMinutes(6))
                && !Startup.WithinLogon(null, logon) && !Startup.WithinLogon(logon, logon.AddSeconds(-5)),
                "Oturum açılırken gelen ikinci kopya ayarları açmaz, sonradan tıklanan açar");
            WindowsClipboard.Exclusions = ["KeePass", "Bitwarden.exe"];
            Require(WindowsClipboard.IsExcludedOwner("keepass") && WindowsClipboard.IsExcludedOwner("Bitwarden")
                && !WindowsClipboard.IsExcludedOwner("notepad") && !WindowsClipboard.IsExcludedOwner(null), "Pano gizlilik istisnaları");
            WindowsClipboard.Exclusions = [];
            string dropFrom = Directory.CreateDirectory(Path.Combine(fixtures, "bırak-kaynak")).FullName;
            string dropTo = Directory.CreateDirectory(Path.Combine(fixtures, "bırak-hedef")).FullName;
            File.WriteAllText(Path.Combine(dropFrom, "rapor.txt"), "a");
            File.WriteAllText(Path.Combine(dropTo, "rapor.txt"), "eski");
            using (var heldLock = new FileStream(shelfFile + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
                Require(window.KeepFiles([Path.Combine(dropFrom, "rapor.txt")]) == 0,
                    "Kilitli pano rafına dosya bırakmak uygulamayı kapatmaz");
            var unavailableFolder = Path.Combine(fixtures, "ayrılmış-sürücü");
            window.SetPreferences(new(DropFolder: unavailableFolder, DropToTray: false));
            Require(window.DropFolder == unavailableFolder
                && CapsuleWindow.CopyInto([Path.Combine(dropFrom, "rapor.txt")], window.DropFolder) == (0, 1)
                && !Directory.Exists(unavailableFolder), "Kayıp hedef başka klasöre yönlendirilmez");
            Require(CapsuleWindow.CopyInto([Path.Combine(dropFrom, "rapor.txt")], "") == (0, 1),
                "Boş hedef çalışma klasörüne yazmaz");
            var dropped = CapsuleWindow.CopyInto([Path.Combine(dropFrom, "rapor.txt"), Path.Combine(dropFrom, "yok.txt")], dropTo);
            Require(dropped == (1, 1) && File.Exists(Path.Combine(dropTo, "rapor (2).txt")), "Bırakma alanı kopyalar ve adı çakıştırmaz");
            var simultaneous = Directory.CreateDirectory(Path.Combine(fixtures, Guid.NewGuid().ToString("N"))).FullName;
            var copies = await Task.WhenAll(Enumerable.Range(0, 12).Select(_ =>
                Task.Run(() => CapsuleWindow.CopyInto([Path.Combine(dropFrom, "rapor.txt")], simultaneous))));
            Require(copies.All(result => result == (1, 0)) && Directory.GetFiles(simultaneous).Length == 12
                && Directory.GetFiles(simultaneous).All(path => File.ReadAllText(path) == "a"),
                "Eşzamanlı bırakmalar birbirinin dosyasını silmez veya atlamaz");
            window.SetPreferences(new(TimerTabOn: false));
            if (!window.Panel.IsVisible) Click(window.Header);
            Click(window.MediaTab);
            Wheel(window.TabStrip, -120);
            window.UpdateLayout();
            Require(window.ClipboardPane.Visibility == Visibility.Visible && window.TimerTab.Visibility != Visibility.Visible, "Kapalı sekme gezinmede atlanır");
            window.SetPreferences(new(Tabs: TabAppearance.Hidden));
            window.UpdateLayout();
            Require(window.TabRow.Visibility != Visibility.Visible && window.ClipboardPane.Visibility == Visibility.Visible, "Sekme değiştirici kapatılabilir");
            Require(CapsuleWindow.WorkspaceDirection(Key.Tab, ModifierKeys.None) == 0
                && CapsuleWindow.WorkspaceDirection(Key.Tab, ModifierKeys.Shift) == 0
                && CapsuleWindow.WorkspaceDirection(Key.Tab, ModifierKeys.Control | ModifierKeys.Alt) == 0,
                "Standart sekme gezinmesi ve diğer birleşimler korunur");
            window.SetPreferences(new(Tabs: TabAppearance.Hidden, TimerTabOn: false));
            window.CycleWorkspace(CapsuleWindow.WorkspaceDirection(Key.Tab, ModifierKeys.Control | ModifierKeys.Shift));
            Require(window.MediaPane.IsVisible, "Ctrl+Shift+Tab gizli çubukta kapalı sekmeyi atlar");
            window.CycleWorkspace(CapsuleWindow.WorkspaceDirection(Key.Tab, ModifierKeys.Control));
            Require(window.ClipboardPane.IsVisible, "Ctrl+Tab gizli çubukta sonraki etkin sekmeye geçer");
            window.ClipSearch.Text = "zzz-bulunmaz";
            Require(window.ClipList.Items.Count == 0, "Pano araması süzer");
            window.ClipSearch.Text = "";
            window.SetPreferences(new(Seek: SeekStyle.Equalizer));
            Click(window.MediaTab);
            window.UpdateLayout();
            Require(window.Timeline.Style == window.Resources["SeekEq"], "EQ ilerleme stili");
            CaptureTheme("kiyan-eq-ilerleme.png");
            Click(window.Header);
            await window.RefreshAsync();
            window.SetPreferences(new(IdleThin: true));
            window.UpdateLayout();
            Require(window.Play.Content is "Duraklat" ? !window.ThinNow && window.Width == DockLayout.TopWidth : window.ThinNow,
                "Çalarken kapsül, boştayken ince çizgi");
            window.SetPreferences(new(TextScale: 115));
            window.UpdateLayout();
            Require(Math.Abs(window.Width - DockLayout.TopWidth * 1.15) < .5, "Metin ölçeği adayı orantılı büyütür");
            CaptureTheme("kiyan-olcek-115.png");
            demoMedia.HasSession = false;
            await window.RefreshAsync();
            window.SetPreferences(new(Clock: IdleClockStyle.Classic));
            window.UpdateLayout();
            Require(window.HeaderText.Text.EndsWith("19:43") && window.HeaderText.Text.Contains('·'), "Klasik kapsül saati tarih ve saat");
            CaptureTheme("kiyan-klasik-saat.png");
            window.SetPreferences(new(Clock: IdleClockStyle.Bold, Clock24: false));
            Require(window.HeaderText.Text == "7:43 ÖS", "12 saat biçimi");
            demoMedia.HasSession = true;
            await window.RefreshAsync();
            var hello = new WelcomeWindow(() => { }, () => { }) { ShowActivated = false };
            hello.Show();
            hello.Left = -20000;
            hello.UpdateLayout();
            await Task.Delay(450);
            var helloImage = new RenderTargetBitmap((int)hello.ActualWidth, (int)hello.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            helloImage.Render((Visual)hello.Content);
            var helloPng = new PngBitmapEncoder();
            helloPng.Frames.Add(BitmapFrame.Create(helloImage));
            using (var helloFile = File.Create(Path.Combine(folder, "kiyan-karsilama.png"))) helloPng.Save(helloFile);
            hello.Close();
            window.SetPreferences(new());
            Require(OverlayHotkey.Describe(OverlayHotkey.Alt, OverlayHotkey.KeyH) == "Alt+H" && OverlayHotkey.Describe(0x3, 0x4B) == "Ctrl+Alt+K",
                "Kısayol adı");
            int toggles = 0;
            using (var custom = new OverlayHotkey(() => true, () => toggles++, _ => true, _ => { }))
            {
                custom.Configure(0x3, 0x4B);
                custom.Update(handle, eligible: true);
                var chordMessage = new MSG { hwnd = handle, message = OverlayHotkey.Message, wParam = new IntPtr(OverlayHotkey.Id), lParam = new IntPtr((0x4B << 16) | 0x3) };
                ComponentDispatcher.RaiseThreadMessage(ref chordMessage);
                var oldChord = chordMessage with { lParam = new IntPtr((OverlayHotkey.KeyH << 16) | OverlayHotkey.Alt) };
                ComponentDispatcher.RaiseThreadMessage(ref oldChord);
                Require(toggles == 1 && custom.Registered, "Değiştirilen kısayol yalnız yeni birleşimde çalışır");
            }
            Require(OverlayHotkey.Describe(0, OverlayHotkey.KeyF10) == "F10"
                && Enumerable.Range(0, 256).All(k => OverlayHotkey.Allows(0, (uint)k) == (k == 0x79)),
                "Yalnız F10 tek başına atanabilir");
            using (var single = new OverlayHotkey(() => true, () => toggles++, _ => true, _ => { }))
            {
                single.Configure(0, OverlayHotkey.KeyF10);
                single.Update(handle, eligible: true);
                var f10 = new MSG { hwnd = handle, message = OverlayHotkey.Message, wParam = new IntPtr(OverlayHotkey.Id), lParam = new IntPtr(0x79 << 16) };
                var altF10 = f10 with { lParam = new IntPtr((0x79 << 16) | 1) };
                ComponentDispatcher.RaiseThreadMessage(ref altF10);
                Require(toggles == 1, "Alt+F10 tek F10 yerine geçmez");
                ComponentDispatcher.RaiseThreadMessage(ref f10);
                Require(toggles == 2, "Tek F10 çalışır");
                single.Configure(0, 0x41);
                ComponentDispatcher.RaiseThreadMessage(ref f10);
                var fallback = f10 with { lParam = new IntPtr((0x48 << 16) | 1) };
                ComponentDispatcher.RaiseThreadMessage(ref fallback);
                Require(toggles == 3, "Geçersiz tek tuşta Alt+H korunur");
            }
            window.SetPreferences(new(LaunchSlots: 6));
            window.UpdateLayout();
            Require(window.ShortcutList.Items.Count == 6, "Hızlı Başlat yuva sayısı artırılabilir");
            if (!window.Panel.IsVisible) Click(window.Header);
            Click(window.ShortcutsTab);
            window.UpdateLayout();
            CaptureTheme("kiyan-alti-yuva.png");
            Click(window.MediaTab);
            window.SetPreferences(new());
            Loc.Language = UiLanguage.English;
            try
            {
                var englishWindow = new CapsuleWindow(new DemoMedia(), test: true);
                englishWindow.Show();
                await englishWindow.RefreshAsync();
                englishWindow.UpdateLayout();
                Require(englishWindow.TrackTitle.Text == "Shore Lights" && Equals(englishWindow.Play.Content, "Pause")
                    && AutomationProperties.GetName(englishWindow.MediaTab) == "Media" && englishWindow.TimeTotal.Text.StartsWith('-'),
                    "English arayüz: parça, düğme ve sekme adları");
                ((IInvokeProvider)new ButtonAutomationPeer(englishWindow.Header).GetPattern(PatternInterface.Invoke)).Invoke();
                await Task.Delay(320);
                var enShot = new RenderTargetBitmap((int)Math.Ceiling(englishWindow.ActualWidth), (int)Math.Ceiling(englishWindow.ActualHeight), 96, 96, PixelFormats.Pbgra32);
                enShot.Render(englishWindow.Shell);
                var enPng = new PngBitmapEncoder();
                enPng.Frames.Add(BitmapFrame.Create(enShot));
                using (var enFile = File.Create(Path.Combine(folder, "kiyan-english.png"))) enPng.Save(enFile);
                var enSettings = new SettingsWindow(new SettingsHost(englishWindow))
                { ShowActivated = false, WindowStartupLocation = WindowStartupLocation.Manual, Left = -20000, Top = -20000 };
                enSettings.Show();
                Require(enSettings.SearchCards("appearance  BLUE").Any(group => group.Title == "Appearance & Themes"
                    && group.Cards.Any(card => card.Tag is string labels && labels.Contains("Accent Glow Color"))),
                    "İngilizce sayfa ve seçili olmayan renk birlikte aranır");
                Require(enSettings.SearchCards("gorunum mavi").Any(group => group.Title == "Appearance & Themes"),
                    "İngilizce arayüzde Türkçe seçenek adları da bulunur");
                enSettings.ShowPage("interaction");
                enSettings.UpdateLayout();
                await Task.Delay(60);
                Require(enSettings.Title == "Kiyan Settings", "English ayarlar penceresi");
                var enSettingsShot = new RenderTargetBitmap((int)enSettings.ActualWidth, (int)enSettings.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                enSettingsShot.Render((Visual)enSettings.Content);
                var enSettingsPng = new PngBitmapEncoder();
                enSettingsPng.Frames.Add(BitmapFrame.Create(enSettingsShot));
                using (var enSettingsFile = File.Create(Path.Combine(folder, "kiyan-english-settings.png"))) enSettingsPng.Save(enSettingsFile);
                enSettings.Close();
                englishWindow.Close();
            }
            finally { Loc.Language = UiLanguage.Turkish; }
            results.Add("Dil: İngilizce panel, düğme, sekme ve ayarlar penceresi çizildi; Türkçe varsayılana dönüldü.");
            Require(VolumeKeys.Intercepts(VolumeKeys.VolumeUp) && VolumeKeys.Intercepts(VolumeKeys.VolumeMute)
                && VolumeKeys.Intercepts(VolumeKeys.VolumeDown) && !VolumeKeys.Intercepts(0x41), "Ses tuşu yakalama kuralı");
            bool skippedKeyInjection = false;
            using (var observer = new KeyObserver())
            {
                int captured = 0;
                Require(observer.Start(), "Gözlemci klavye kancası kuruldu");
                using var volumeKeys = new VolumeKeys(_ => captured++);
                Require(volumeKeys.Start(), "Ses tuşu kancası kuruldu");
                KeyObserver.Send((byte)VolumeKeys.VolumeUp);
                for (int wait = 0; wait < 20 && captured == 0; wait++) await Task.Delay(50);
                await Task.Delay(150);
                if (observer.VolumeKeysSeen > 0) KeyObserver.Send((byte)VolumeKeys.VolumeDown);
                // Hiçbir kanca tuşu görmediyse Windows yapay girdiyi engellemiştir (ör. ön planda yükseltilmiş pencere, CI); hata değil.
                if (captured == 0 && observer.VolumeKeysSeen == 0) skippedKeyInjection = true;
                else Require(captured == 1 && observer.VolumeKeysSeen == 0,
                    $"Gerçek ses tuşu Kiyan'da kalır, Windows'a ulaşmaz (kiyan={captured}, sonraki={observer.VolumeKeysSeen})");
            }
            results.Add(skippedKeyInjection
                ? "Ses tuşu kancası: ATLANDI · Windows yapay tuş olayını hiçbir kancaya iletmedi (ön planda yükseltilmiş pencere veya CI). Kural testleri geçti."
                : "Ses tuşu kancası: Gerçek klavye olayı Kiyan'da yakalandı, zincirdeki sonraki dinleyiciye (Windows) ulaşmadı; sistem sesi değişmedi.");
            if (window.Panel.IsVisible) Click(window.Header);
            int volumeBefore = demoAudio.Read().Percent;
            window.HandleVolumeKey(VolumeKeys.VolumeDown);
            window.UpdateLayout();
            Require(demoAudio.Read().Percent == volumeBefore - 2 && window.NoticeVisible && window.HeaderText.Text.EndsWith($"%{volumeBefore - 2}"),
                "Yakalanan ses tuşu sesi kısar ve Kiyan göstergesini açar");
            window.HandleVolumeKey(VolumeKeys.VolumeMute);
            Require(demoAudio.Read().Muted && window.HeaderText.Text == "Sessiz", "Yakalanan sessiz tuşu");
            window.HandleVolumeKey(VolumeKeys.VolumeUp);
            Require(!demoAudio.Read().Muted && demoAudio.Read().Percent == volumeBefore, "Ses açma tuşu sessizi kaldırır");
            window.ClearNotice();
            foreach (int bits in new[] { 8, 16, 24, 32 })
            {
                int stride = bits / 8;
                var stereo = new byte[stride * 2 + 1];
                stereo[stride - 1] = bits == 8 ? (byte)192 : (byte)64;
                stereo[2 * stride - 1] = bits == 8 ? (byte)64 : (byte)192;
                var encoded = MusicRadar.ToPcmWav(stereo, new NAudio.Wave.WaveFormat(48000, bits, 2));
                int start = encoded.AsSpan().IndexOf("data"u8) + 8;
                Require(encoded.Length == start + 4 && BitConverter.ToInt16(encoded, start) == 16384
                    && BitConverter.ToInt16(encoded, start + 2) == -16384, $"{bits} bit PCM kanal sırası ve eksik kare");
            }
            var floatFormat = NAudio.Wave.WaveFormat.CreateIeeeFloatWaveFormat(48000, 2);
            var floats = new byte[48000 * 2 * 4 / 10];
            for (int i = 0; i < floats.Length / 4; i++) BitConverter.GetBytes((float)Math.Sin(i / 20.0) * .5f).CopyTo(floats, i * 4);
            var wav = MusicRadar.ToPcmWav(floats, floatFormat);
            int dataChunk = wav.AsSpan().IndexOf("data"u8);
            Require(System.Text.Encoding.ASCII.GetString(wav, 0, 4) == "RIFF" && BitConverter.ToInt16(wav, 34) == 16 && dataChunk > 0
                && BitConverter.ToInt32(wav, dataChunk + 4) == floats.Length / 2, $"Radar örneği 16 bit PCM WAV'a çevrilir ({wav.Length})");
            Require(MusicRadar.HasAudio(wav) && !MusicRadar.HasAudio(MusicRadar.ToPcmWav([], floatFormat))
                && !MusicRadar.HasAudio(MusicRadar.ToPcmWav(new byte[floats.Length], floatFormat)), "Sessiz örnek ayırt edilir");
            var silentWithTail = MusicRadar.ToPcmWav(new byte[floats.Length], floatFormat).Concat(new byte[] { 255, 127 }).ToArray();
            Require(!MusicRadar.HasAudio(silentWithTail) && !MusicRadar.HasAudio(wav[..^1]),
                "Ses dışı baytlar ve yarım WAV kaydı hizmete gönderilmez");
            var badSizes = (byte[])wav.Clone();
            Array.Fill(badSizes, (byte)255, dataChunk + 4, 4);
            Require(!MusicRadar.HasAudio(badSizes), "Taşan ses bölümü boyutu reddedilir");
            Require(MusicRadar.Parse("{\"status\":\"success\",\"result\":{\"artist\":\"Sanatçı\",\"title\":\"Parça\"}}") is { Found: true, Message: "Sanatçı — Parça" }
                && MusicRadar.Parse("{\"status\":\"success\",\"result\":null}") is { Found: false }
                && MusicRadar.Parse("{\"status\":\"error\",\"error\":{\"error_code\":900,\"error_message\":\"Geçersiz anahtar\"}}").Message.EndsWith("Geçersiz anahtar"),
                "AudD yanıtı çözülür");
            Require(!MusicRadar.Parse("null").Found && !MusicRadar.Parse("""{"result":{"title":5}}""").Found
                && MusicRadar.Parse("""{"result":{"title":" Solo "}}""") is { Found: true, Message: "Solo" },
                "Geçersiz radar yanıtı ve sanatçısız parça");
            string savedHistoryPath = RadarHistory.FilePath;
            RadarHistory.FilePath = Path.Combine(fixtures, "radar-test.json");
            try
            {
                File.WriteAllText(RadarHistory.FilePath, """[null,{"Title":" "},{"Title":" Solo "}]""");
                RadarHistory.Add(" ", "Solo");
                Require(RadarHistory.Load() is [{ Label: "Solo" }], "Bozuk radar girdileri atlanır, aynı parça tek kalır");
            }
            finally { RadarHistory.FilePath = savedHistoryPath; }
            string realTokenPath = MusicRadar.TokenPath;
            MusicRadar.TokenPath = Path.Combine(fixtures, "audd.dat");
            try
            {
                MusicRadar.SaveToken(" deneme-anahtari ");
                Require(MusicRadar.HasToken && MusicRadar.LoadToken() == "deneme-anahtari"
                    && !System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(MusicRadar.TokenPath)).Contains("deneme"), "Radar anahtarı şifreli saklanır");
                var demoHost = new SettingsHost(window);
                demoHost.SaveRadarToken("demo");
                demoHost.ClearRadarToken();
                Require(MusicRadar.LoadToken() == "deneme-anahtari", "Demo mevcut radar anahtarını değiştirmez");
                MusicRadar.ClearToken();
                Require(!MusicRadar.HasToken, "Radar anahtarı silinir");
            }
            finally { MusicRadar.TokenPath = realTokenPath; }
            Click(window.Header);
            Click(window.MediaTab);
            var sampleReady = new TaskCompletionSource<byte[]>();
            bool submitted = false;
            var listeningTask = window.RunRadarAsync(_ => sampleReady.Task, (_, _) =>
            {
                submitted = true;
                return Task.FromResult(new RadarResult(false, "test"));
            });
            Click(window.RadarButton);
            sampleReady.SetResult(wav);
            await listeningTask;
            Require(!submitted && window.RadarMessage is null, "Dinleme iptali geç gelen örneği göndermez");
            var replyReady = new TaskCompletionSource<RadarResult>();
            var recognizingTask = window.RunRadarAsync(_ => Task.FromResult(wav), (_, _) => replyReady.Task);
            Click(window.RadarButton);
            replyReady.SetResult(new RadarResult(false, "geç yanıt"));
            await recognizingTask;
            Require(window.RadarMessage is null, "İptal edilen tanıma yanıtı gösterilmez");
            Click(window.RadarButton);
            window.UpdateLayout();
            Require(window.RadarResult.Text == "Demo · Kıyı Işıkları" && window.RadarBadge.IsVisible && !window.MiddleInfo.IsVisible, "Radar sonucu panelde gösterilir");
            CaptureTheme("kiyan-muzik-radari.png");
            window.ShowRadarMessage(null);
            Click(window.Header);
            results.Add("Ses tuşları ve Müzik Radarı: Tuş yakalama kuralı, yakalanan tuşla ses/sessiz ve Kiyan göstergesi, WAV dönüşümü, AudD yanıtı, şifreli anahtar ve panel sonucu geçti. Ağ isteği yapılmadı.");
            results.Add("Dynamic Edge ayarları: Saklama süresi ve sabitleme, gizlilik istisnaları, bırakma alanı, sekme kapatma/atlama, pano araması, EQ çubuğu, boşta ince çizgi, metin ölçeği, klasik ve 12 saatlik saat, karşılama ekranı geçti.");
            results.Add("Ek özellikler: Ses göstergesi (ince çizgi ve yan kenarda), kulaklık bildirimi, LRC sözleri ve küçük adada söz, dört evcil hayvan ve dört masaüstü saat stili geçti. Ağ isteği yapılmadı.");
            var options = window.BuildOptionsMenu(window.Options, IntPtr.Zero);
            var search = ((StackPanel)((MenuItem)options.Items[0]).Header).Children.OfType<TextBox>().Single();
            Require(AutomationProperties.GetName(search) == "Ayar ara", "Ayar aramasının erişilebilir adı");
            var appearanceMenu = FindOption(options.Items, "Görünüm");
            var accentMenu = FindOption(appearanceMenu.Items, "Vurgu rengi");
            var blueOption = FindOption(accentMenu.Items, "Mavi");
            var amberOption = FindOption(accentMenu.Items, "Kehribar");
            var dockMenu = FindOption(options.Items, "Konum");
            search.Text = "gorunum vurgu mavi";
            Require(appearanceMenu.Visibility == Visibility.Visible && accentMenu.Visibility == Visibility.Visible &&
                blueOption.Visibility == Visibility.Visible && amberOption.Visibility == Visibility.Collapsed &&
                dockMenu.Visibility == Visibility.Collapsed, "Alt menü yolu ve Türkçe harfler aramada eşleşir");
            blueOption.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Require(((SolidColorBrush)window.Resources["Accent"]).Color ==
                OverlayPalette.Create(ColorMode.Dark, AccentChoice.Blue, SystemParameters.HighContrast).Accent,
                "Arama özgün ayar eylemine ulaşır");
            search.Text = "yatay konum";
            var offsetResult = FindOption(dockMenu.Items, "Yatay konum");
            Require(dockMenu.Visibility == Visibility.Visible && offsetResult.Visibility == Visibility.Visible &&
                ((MenuItem)offsetResult.Items[0]).Visibility == Visibility.Visible, "Arama yatay konum kaydırıcısını korur");
            var noResults = FindOption(options.Items, "Eşleşen ayar yok");
            search.Text = "böyle bir seçenek yok";
            Require(noResults.Visibility == Visibility.Visible && dockMenu.Visibility == Visibility.Collapsed,
                "Sonuç yok durumu");
            search.Clear();
            Require(noResults.Visibility == Visibility.Collapsed && appearanceMenu.Visibility == Visibility.Visible &&
                amberOption.Visibility == Visibility.Visible && dockMenu.Visibility == Visibility.Visible,
                "Arama temizlenince tüm ayarlar geri gelir");
            results.Add("Ayar araması: Türkçe ve harf farkları, iç içe seçenekler, özgün eylem ve kaydırıcı, sonuç yok ve temizleme geçti.");
            results.Add("Fare hareketi: Yatay vuruşlar, hassasiyet, bekleme, çapraz ve yavaş hareket, kalıcı tercih ve odaksız gizle/göster geçti.");
            results.Add("Tema: Açık/koyu vurgu kontrastları, Windows renklerine salt okunur erişim, sistem görünümünü izleme, tercih yaz/oku ve iki PNG geçti.");
            results.Add("Erişilebilirlik: UI Automation ile açma, parça sarma ve ses ayarı, kontrol adları, yüksek kontrast renkleri, animasyonsuz geçiş ve pasif pencere doğrulandı.");
            results.Add("Kenar ve sekmeler: Ekran sınırları, DPI, ayrılmış çalışma alanı, bekleme, manuel kapatma, dönüş ve tekerlek geçişleri geçti. Sistem imleci hareket ettirilmedi.");
            results.Add($"GEÇTİ: Açma/kapama, ileri/geri, oynat/duraklat, sarma, kaynak değiştirme, geri sayım, tur kaydı, açık tema, kenar konumları, ses seviyesi, sessize alma ve tam ekran sınır hesapları ({clock.ElapsedMilliseconds} ms).");

            Button ShortcutButton(int index)
            {
                var container = window.ShortcutList.ItemContainerGenerator.ContainerFromIndex(index)
                    ?? throw new InvalidOperationException("Kısayol satırı oluşturulmadı.");
                var grid = (Grid)VisualTreeHelper.GetChild(container, 0);
                return (Button)grid.Children[0];
            }

            void CaptureTheme(string name)
            {
                var preview = new RenderTargetBitmap((int)Math.Ceiling(window.ActualWidth),
                    (int)Math.Ceiling(window.ActualHeight), 96, 96, PixelFormats.Pbgra32);
                preview.Render(window.Shell);
                var output = new PngBitmapEncoder();
                output.Frames.Add(BitmapFrame.Create(preview));
                using var file = File.Create(Path.Combine(folder, name));
                output.Save(file);
            }
        }
        catch (Exception error) { exit = 1; results.Add("BAŞARISIZ: " + error); }
        finally { window?.Close(); File.WriteAllLines(Path.Combine(folder, "test-sonucu.txt"), results); }
        return exit;
    }

    private static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    private static MenuItem FindOption(ItemCollection items, string header) =>
        items.OfType<MenuItem>().Single(item => Equals(item.Header, header));
    private static void Wheel(UIElement target, int delta) =>
        target.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, delta) { RoutedEvent = Mouse.MouseWheelEvent });
    private static bool HorizontalWheel(IntPtr handle, int delta, int time, Point point)
    {
        var message = new MSG
        {
            hwnd = handle, message = HorizontalTabScroll.Message, time = time,
            wParam = new IntPtr((long)delta << 16),
            lParam = new IntPtr((long)(ushort)Math.Round(point.X) | ((long)(ushort)Math.Round(point.Y) << 16))
        };
        return ComponentDispatcher.RaiseThreadMessage(ref message);
    }
    private sealed class LyricHandler : System.Net.Http.HttpMessageHandler
    {
        internal int Calls;
        protected override Task<System.Net.Http.HttpResponseMessage> SendAsync(System.Net.Http.HttpRequestMessage request,
            System.Threading.CancellationToken cancellationToken)
        {
            Calls++;
            string time = request.RequestUri!.Query.Contains("duration=240") ? "Uzun" : "Kısa";
            return Task.FromResult(new System.Net.Http.HttpResponseMessage(Calls switch
            {
                1 => System.Net.HttpStatusCode.ServiceUnavailable,
                4 => System.Net.HttpStatusCode.NotFound,
                _ => System.Net.HttpStatusCode.OK
            }) { Content = new System.Net.Http.StringContent(System.Text.Json.JsonSerializer.Serialize(new { syncedLyrics = "[00:01]" + time })) });
        }
    }

    private static async Task CheckLyricCache()
    {
        var handler = new LyricHandler();
        using var client = new System.Net.Http.HttpClient(handler);
        var lyrics = new Lyrics(client);
        var song = LyricKey.From("A", "B", 180.1);
        Require(await lyrics.FindAsync(song, default) is null
            && await lyrics.FindAsync(song, default) is [{ Text: "Kısa" }]
            && await lyrics.FindAsync(LyricKey.From("A", "B", 180.2), default) is [{ Text: "Kısa" }]
            && await lyrics.FindAsync(song with { Seconds = 240 }, default) is [{ Text: "Uzun" }]
            && handler.Calls == 3, "Geçici hata yeniden denenir, süre farklıysa sözler karışmaz");
        var missing = song with { Title = "C" };
        Require(await lyrics.FindAsync(missing, default) is [] && await lyrics.FindAsync(missing, default) is []
            && handler.Calls == 4, "Bulunamayan sözler için istek tekrarlanmaz");
        for (int i = 0; i < 64; i++) await lyrics.FindAsync(song with { Title = i.ToString() }, default);
        Require(await lyrics.FindAsync(song, default) is [{ Text: "Kısa" }] && handler.Calls == 69, "Eski sözler bellekten çıkar");
        try
        {
            await lyrics.FindAsync(song, new System.Threading.CancellationToken(true));
            Require(false, "İptal edilen sorgu önbellekten dönmemeli");
        }
        catch (OperationCanceledException) { }
    }

    private static bool Gesture(ShakeSensitivity sensitivity, int distance, int rise, int milliseconds)
    {
        var detector = new MouseShake();
        detector.Sample(new(0, 0), 0, sensitivity);
        return detector.Sample(new(distance, rise), milliseconds, sensitivity)
            || detector.Sample(new(0, 0), milliseconds * 2, sensitivity)
            || detector.Sample(new(distance, rise), milliseconds * 3, sensitivity)
            || detector.Sample(new(0, 0), milliseconds * 4, sensitivity);
    }
    private static void Require(bool valid, string step)
    {
        if (!valid) throw new InvalidOperationException(step);
    }
}
