using System;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Media;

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
        ImageSource? artwork = track?.Artwork;
        if (mediaArtwork != artwork)
        {
            mediaArtwork = artwork;
            var brush = artwork is null ? null : new ImageBrush(artwork) { Stretch = Stretch.UniformToFill };
            Cover.Fill = ArtWash.Background = HeaderArt.Fill = brush;
        }
        Cover.Visibility = artwork is null ? Visibility.Collapsed : Visibility.Visible;
        HeaderArt.Visibility = Cover.Visibility;
        HeaderPulse.Visibility = artwork is null ? Visibility.Visible : Visibility.Collapsed;
        UpdateArtworkWash();
        UpdateHeaderText();
        UpdateTicker();
    }

    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    internal string FormatClock(DateTimeOffset moment, bool digitsOnly = false) => preferences.Clock24
        ? moment.ToString("HH:mm", CultureInfo.InvariantCulture)
        : moment.ToString("h:mm", CultureInfo.InvariantCulture) + (digitsOnly ? "" : moment.Hour < 12 ? Loc.T(" ÖÖ") : Loc.T(" ÖS"));

    /// <summary>Kullanıcı ince çizgiyi seçtiyse ya da boştayken otomatik daralma açık ve hiçbir şey çalmıyorsa.</summary>
    internal bool ThinNow => preferences.ThinLine || preferences.IdleThin && !isPlaying && countdownHeader is null;

    private void UpdateArtworkWash() => ArtWash.Visibility =
        preferences.ArtworkAmbience && !highContrastAppearance && mediaArtwork is not null
            ? Visibility.Visible : Visibility.Collapsed;

    private void UpdateHeaderText()
    {
        bool notice = !expanded && noticeText is not null;
        bool horizontalCompact = !expanded && !notice && !ThinNow && preferences.Edge is DockEdge.Top or DockEdge.Bottom;
        bool showTimer = !expanded && countdownHeader is not null;
        string? widget = horizontalCompact && !showTimer && !hasMedia ? IdleWidgetText() : null;
        bool idle = widget is null && horizontalCompact && !showTimer && !hasMedia && preferences.IdleInfo == IdleWidget.Clock
            && preferences.Clock != IdleClockStyle.Off;
        bool companion = horizontalCompact && !showTimer && isPlaying && preferences.ClockWhilePlaying;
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
        HeaderText.Text = notice ? noticeText! : classic ? moment.ToString("ddd d MMM", Turkish) + "  ·  " + time
            : idle ? time : showTimer ? countdownHeader! : widget ?? lyric ?? mediaHeader;
        if (notice) { HeaderText.FontSize = 12; }
        HeaderClock.Visibility = dots ? Visibility.Visible : Visibility.Collapsed;
        HeaderClock.Text = dots ? time : "";
        CompanionClock.Visibility = companion ? Visibility.Visible : Visibility.Collapsed;
        CompanionClock.Text = companion ? time : "";
        bool eq = isPlaying && !showTimer && !idle && !notice;
        HeaderBolt.Visibility = eq && widget is null ? Visibility.Visible : Visibility.Collapsed;
        HeaderEq.Visibility = eq ? Visibility.Visible : Visibility.Collapsed;
        HeaderEq.Level = eq ? 60 : 0;
        HeaderChevron.Visibility = eq || notice ? Visibility.Collapsed : Visibility.Visible;
        AutomationProperties.SetHelpText(Header, ThinHeader.Visibility == Visibility.Visible ? Loc.T("İnce şerit")
            : time.Length == 0 ? "" : $"Saat {time}");
    }
}
