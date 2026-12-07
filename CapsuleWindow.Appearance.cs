using System;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Media;

namespace Kiyan;

public partial class CapsuleWindow
{
    private string mediaHeader = "Kiyan · Medya";
    private bool hasMedia;
    private bool isPlaying;
    private bool highContrastAppearance;
    private ImageSource? mediaArtwork;

    private void UpdateMediaAppearance(Track? track)
    {
        hasMedia = track is { Sources: > 0 };
        isPlaying = track is { Playing: true };
        mediaHeader = track is { CanToggle: true } or { Playing: true } ? track.Title : "Kiyan · Medya";
        ImageSource? artwork = track?.Artwork;
        if (mediaArtwork != artwork)
        {
            mediaArtwork = artwork;
            var brush = artwork is null ? null : new ImageBrush(artwork) { Stretch = Stretch.UniformToFill };
            Cover.Fill = ArtWash.Background = brush;
        }
        Cover.Visibility = artwork is null ? Visibility.Collapsed : Visibility.Visible;
        UpdateArtworkWash();
        UpdateHeaderText();
    }

    private void UpdateArtworkWash() => ArtWash.Visibility =
        preferences.ArtworkAmbience && !highContrastAppearance && mediaArtwork is not null
            ? Visibility.Visible : Visibility.Collapsed;

    private void UpdateHeaderText()
    {
        bool horizontalCompact = !expanded && !preferences.ThinLine && preferences.Edge is DockEdge.Top or DockEdge.Bottom;
        bool showTimer = !expanded && countdownHeader is not null;
        bool idle = horizontalCompact && !showTimer && !hasMedia && preferences.Clock != IdleClockStyle.Off;
        bool companion = horizontalCompact && !showTimer && isPlaying && preferences.ClockWhilePlaying;
        string time = idle || companion ? wallClock().ToString("HH:mm", CultureInfo.InvariantCulture) : "";
        bool dots = idle && preferences.Clock == IdleClockStyle.Dots;
        HeaderText.Visibility = dots ? Visibility.Collapsed : Visibility.Visible;
        HeaderText.FontSize = idle ? 19 : 12;
        HeaderText.Text = idle ? time : showTimer ? countdownHeader! : mediaHeader;
        HeaderClock.Visibility = dots ? Visibility.Visible : Visibility.Collapsed;
        HeaderClock.Text = dots ? time : "";
        CompanionClock.Visibility = companion ? Visibility.Visible : Visibility.Collapsed;
        CompanionClock.Text = companion ? time : "";
        AutomationProperties.SetHelpText(Header, ThinHeader.Visibility == Visibility.Visible ? "İnce şerit"
            : time.Length == 0 ? "" : $"Saat {time}");
    }
}
