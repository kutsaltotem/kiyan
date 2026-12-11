using System;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Kiyan;

public partial class CapsuleWindow
{
    private string mediaHeader = Loc.T("Kiyan · Medya");
    private bool hasMedia;
    private bool isPlaying;
    private bool highContrastAppearance;
    private ImageSource? mediaArtwork;

    private void UpdateMediaAppearance(Track? track)
    {
        bool thinBefore = ThinNow;
        hasMedia = track is { Sources: > 0 };
        isPlaying = track is { Playing: true };
        if (thinBefore != ThinNow && !expanded) Dispatcher.BeginInvoke(new Action(ApplyNoticeLayout));
        mediaHeader = track is { CanToggle: true } or { Playing: true } ? track.Title : Loc.T("Kiyan · Medya");
        // Gerçek parça değişimi: oturum varken kimlik (uygulama, başlık, sanatçı) değişti. İlk açılışta ve oturum
        // gelip giderken geçiş yapılmaz; aynı parçanın periyodik okumaları ve sonradan gelen sanatçı/başlık
        // (metadata yenilemesi) geçişi ikinci kez oynatmaz.
        bool trackChanged = TrackChange.IsNewTrack(shownTrack, track);
        shownTrack = track is { Sources: > 0 } ? track : null;
        long now = Environment.TickCount64;
        if (trackChanged) trackChangedAt = now;
        ImageSource? artwork = track?.Artwork;
        bool artworkChanged = mediaArtwork != artwork;
        if (artworkChanged)
        {
            mediaArtwork = artwork;
            var brush = artwork is null ? null : new ImageBrush(artwork) { Stretch = Stretch.UniformToFill };
            Cover.Fill = ArtWash.Background = HeaderArt.Fill = brush;
        }
        Cover.Visibility = artwork is null ? Visibility.Collapsed : Visibility.Visible;
        HeaderArt.Visibility = Cover.Visibility;
        HeaderPulse.Visibility = artwork is null ? Visibility.Visible : Visibility.Collapsed;
        UpdateArtworkWash();
        if (artworkChanged) RefreshArtworkAccent();
        if (!hasMedia)
        {
            trackChangedAt = long.MinValue / 2;
            FadeInTrackVisuals(includeTitle: true, reset: true);
        }
        else if (trackChanged) FadeInTrackVisuals(includeTitle: true, resetCover: !artworkChanged);
        // Windows kapağı çoğu zaman parçadan bir okuma sonra gelir; bu gecikmeli kapak da yumuşak belirsin.
        // Parça geçişi hâlâ sürüyorsa kapak zaten 0'dan çıkıyor; baştan başlatmak görünür bir sıçrama yapardı.
        else if (artworkChanged && artwork is not null && now - trackChangedAt is >= TrackFadeMs and < LateArtworkWindow)
            FadeInTrackVisuals(includeTitle: false);
    }

    private const long LateArtworkWindow = 3000;
    private const int TrackFadeMs = 200;
    private static readonly Duration TrackFade = new(TimeSpan.FromMilliseconds(TrackFadeMs));
    private Track? shownTrack;
    private long trackChangedAt = long.MinValue / 2;

    /// <summary>
    /// Parça değişince yeni kapak ve başlığı ~200 ms'de belirtir. İçerik anında değişir, yalnızca opaklık
    /// 0'dan öğenin kendi değerine çıkar (ortam arka planı .16'ya). Hızlı art arda değişimlerde animasyon
    /// baştan başlar ve her zaman son değişimden en geç 200 ms sonra tam görünür. Azaltılmış harekette
    /// ya da pencere görünmezken animasyon yapılmaz, varsa yarım kalanı temizlenir.
    /// </summary>
    private void FadeInTrackVisuals(bool includeTitle, bool resetCover = false, bool reset = false)
    {
        bool motion = !reset && IsVisible && animationsEnabled();
        Fade(Cover);
        Fade(HeaderArt);
        Fade(ArtWash);
        if (includeTitle)
        {
            Fade(TitleBlock);
            Fade(HeaderText);
        }

        void Fade(UIElement element)
        {
            if (!motion || resetCover && (element == Cover || element == HeaderArt || element == ArtWash))
            {
                element.BeginAnimation(OpacityProperty, null);
                return;
            }
            // Yalnızca From: hedef öğenin XAML'deki temel opaklığıdır; FillBehavior.Stop ile bitince temel değere döner.
            var animation = new DoubleAnimation { From = 0, Duration = TrackFade, FillBehavior = FillBehavior.Stop,
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
            animation.Freeze();
            element.BeginAnimation(OpacityProperty, animation, HandoffBehavior.SnapshotAndReplace);
        }
    }


    internal string FormatClock(DateTimeOffset moment, bool digitsOnly = false) => preferences.Clock24
        ? moment.ToString("HH:mm", CultureInfo.InvariantCulture)
        : moment.ToString("h:mm", CultureInfo.InvariantCulture) + (digitsOnly ? "" : moment.Hour < 12 ? Loc.T(" ÖÖ") : Loc.T(" ÖS"));

    /// <summary>Kullanıcı ince çizgiyi seçtiyse ya da boştayken otomatik daralma açık ve hiçbir şey çalmıyorsa.</summary>
    internal bool ThinNow => preferences.ThinLine || preferences.IdleThin && !isPlaying && countdownHeader is null;

    private void WashSizeChanged(object sender, SizeChangedEventArgs e) => UpdateWashClip();

    // Border.ClipToBounds yalnız dikdörtgeni keser. Bulanık kapak çentik ve kapsül
    // köşelerinden taşmasın. Boyutlar düzen koordinatlarında, DPI zaten uygulanıyor.
    private void UpdateWashClip()
    {
        double w = WashViewport.ActualWidth, h = WashViewport.ActualHeight;
        if (w <= 0 || h <= 0 || ArtWash.Visibility != Visibility.Visible) return;
        var corners = Shell.CornerRadius;
        double Radius(double value) => Math.Clamp(value - 1, 0, Math.Min(w, h) / 2);
        double tl = Radius(corners.TopLeft), tr = Radius(corners.TopRight);
        double bl = Radius(corners.BottomLeft), br = Radius(corners.BottomRight);
        var clip = new StreamGeometry();
        using (var path = clip.Open())
        {
            void Corner(Point start, Point end, double radius)
            {
                path.LineTo(start, true, false);
                if (radius > 0) path.ArcTo(end, new Size(radius, radius), 0, false, SweepDirection.Clockwise, true, false);
            }
            path.BeginFigure(new Point(tl, 0), true, true);
            Corner(new(w - tr, 0), new(w, tr), tr);
            Corner(new(w, h - br), new(w - br, h), br);
            Corner(new(bl, h), new(0, h - bl), bl);
            Corner(new(0, tl), new(tl, 0), tl);
        }
        clip.Freeze();
        WashViewport.Clip = clip;
    }

    private void UpdateArtworkWash()
    {
        var previous = ArtWash.Visibility;
        ArtWash.Visibility = preferences.ArtworkAmbience && !highContrastAppearance && mediaArtwork is not null
            ? Visibility.Visible : Visibility.Collapsed;
        if (previous != ArtWash.Visibility) UpdateWashClip();
    }

    private void UpdateHeaderText()
    {
        bool notice = !expanded && noticeText is not null;
        bool horizontalCompact = !expanded && !notice && !ThinNow && preferences.Edge is DockEdge.Top or DockEdge.Bottom;
        bool showTimer = !expanded && countdownHeader is not null;
        // Medya ve zamanlayıcı yokken en öncelikli canlı etkinlik başlık satırını kullanır.
        var activity = horizontalCompact && !showTimer && !hasMedia ? TopActivity : null;
        string? widget = horizontalCompact && !showTimer && !hasMedia && activity is null ? IdleWidgetText() : null;
        bool idle = widget is null && activity is null && horizontalCompact && !showTimer && !hasMedia && preferences.IdleInfo == IdleWidget.Clock
            && preferences.Clock != IdleClockStyle.Off;
        // Müzik çalarken de pil / CPU bileşeni (Dynamic Edge: "Show Modular Widgets While Playing").
        bool widgetCompanion = horizontalCompact && !showTimer && isPlaying && preferences.WidgetWhilePlaying
            && preferences.IdleInfo is IdleWidget.Battery or IdleWidget.Cpu or IdleWidget.Memory;
        bool companion = horizontalCompact && !showTimer && isPlaying && (preferences.ClockWhilePlaying || widgetCompanion);
        string? trackTime = horizontalCompact && !showTimer ? CompactTrackTime : null;
        HeaderTrackTime.Text = trackTime ?? "";
        HeaderTrackTime.Visibility = trackTime is null ? Visibility.Collapsed : Visibility.Visible;
        var moment = wallClock();
        string time = idle || companion ? FormatClock(moment, digitsOnly: idle && preferences.Clock == IdleClockStyle.Dots) : "";
        bool dots = idle && preferences.Clock == IdleClockStyle.Dots;
        bool classic = idle && preferences.Clock == IdleClockStyle.Classic;
        HeaderText.Visibility = dots ? Visibility.Collapsed : Visibility.Visible;
        HeaderText.FontSize = idle && !classic ? 19 : 12;
        string? lyric = !expanded && preferences.LyricsCompact && isPlaying ? CurrentLyric : null;
        HeaderText.Text = notice ? noticeText! : classic ? moment.ToString("ddd d MMM", Loc.Culture) + "  ·  " + time
            : idle ? time : showTimer ? countdownHeader! : activity is not null ? FirstLine(activity.Detail) + (Activities.Count > 1 ? $"  +{Activities.Count - 1}" : "")
            : widget ?? lyric ?? mediaHeader;
        RenderActivityChip(horizontalCompact, hasMedia || showTimer);
        if (notice) { HeaderText.FontSize = 12; }
        HeaderClock.Visibility = dots ? Visibility.Visible : Visibility.Collapsed;
        HeaderClock.Text = dots ? time : "";
        CompanionClock.Visibility = companion ? Visibility.Visible : Visibility.Collapsed;
        CompanionClock.Text = !companion ? "" : widgetCompanion ? IdleWidgetText() ?? time : time;
        bool eq = isPlaying && !showTimer && !idle && !notice;
        HeaderBolt.Visibility = eq && widget is null ? Visibility.Visible : Visibility.Collapsed;        HeaderEq.Visibility = eq ? Visibility.Visible : Visibility.Collapsed;
        HeaderEq.Level = eq ? 60 : 0;
        HeaderChevron.Visibility = eq || notice ? Visibility.Collapsed : Visibility.Visible;
        AutomationProperties.SetHelpText(Header, notice ? noticeText! : ThinHeader.Visibility == Visibility.Visible ? Loc.T("İnce şerit")
            : time.Length == 0 ? "" : Loc.Language == UiLanguage.English ? $"Time {time}" : $"Saat {time}");
    }
}
