using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using Windows.UI.ViewManagement;

namespace Kiyan;

public partial class CapsuleWindow
{
    private UISettings? windowsColors;
    internal event Action? PaletteChanged;

    internal void ApplyPalette(ColorMode mode, bool? highContrast = null, AccentChoice? accent = null)
    {
        bool contrast = highContrast ?? SystemParameters.HighContrast;
        highContrastAppearance = contrast;
        AccentChoice selection = accent ?? preferences.Accent;
        Color? background = null, accentColor = null;
        if (!contrast && (mode == ColorMode.Windows || selection == AccentChoice.Windows))
        {
            try
            {
                if (windowsColors is null)
                {
                    windowsColors = new UISettings();
                    windowsColors.ColorValuesChanged += WindowsColorsChanged;
                }
                if (mode == ColorMode.Windows) background = ToColor(windowsColors.GetColorValue(UIColorType.Background));
                if (selection == AccentChoice.Windows) accentColor = ToColor(windowsColors.GetColorValue(UIColorType.Accent));
            }
            catch (Exception error) when (error is COMException or UnauthorizedAccessException or InvalidOperationException) { }
        }
        // Yüksek kontrastta kapak hiç okunmaz; sistem renkleri geçerlidir.
        Color? artworkColor = !contrast && selection == AccentChoice.Artwork ? ArtworkAccentColor() : null;

        var palette = OverlayPalette.Create(mode, selection, contrast, background, accentColor, preferences.Surface, artworkColor);
        SetBrush("Ink", palette.Ink);
        bool glass = !contrast && preferences.Surface == SurfaceStyle.Glass && palette.Surface.R < 128;
        SetBrush("Surface", glass ? Color.FromArgb(0xD8, palette.Surface.R, palette.Surface.G, palette.Surface.B) : palette.Surface);
        // "Albüm kapağı" vurgusunda zaman çizgisi de kapak rengini alır.
        SetBrush("Seek", artworkColor is not null && !contrast ? palette.Accent : palette.Seek);
        SetBrush("Selected", palette.Selected);
        SetBrush("SeekTrack", palette.SeekTrack);
        SetBrush("Danger", palette.Danger);
        SetBrush("DangerFill", palette.DangerFill);
        SetBrush("Outline", palette.Outline);
        SetBrush("ControlFill", palette.ControlFill);
        SetBrush("MutedInk", palette.MutedInk);
        SetBrush("Accent", palette.Accent);
        SetBrush("AccentInk", palette.AccentInk);
        SetBrush("ButtonOutline", contrast ? SystemColors.WindowTextColor : Colors.Transparent);
        var eq = new LinearGradientBrush(palette.EqLow, palette.EqHigh, new Point(0, 1), new Point(0, 0));
        eq.Freeze();
        Resources["EqBar"] = eq;
        Foreground = (Brush)Resources["Ink"];
        UpdateArtworkWash();
        UpdateCoverGlow();
        PaletteChanged?.Invoke();
    }

    private ImageSource? accentArtworkSource;
    private Color? accentArtworkColor;

    /// <summary>Geçerli kapağın vurgu tonu; yalnızca kapak nesnesi değişince örneklenir.</summary>
    private Color? ArtworkAccentColor()
    {
        if (!ReferenceEquals(accentArtworkSource, mediaArtwork))
        {
            accentArtworkSource = mediaArtwork;
            accentArtworkColor = ArtworkAccent.Sample(mediaArtwork);
        }
        return accentArtworkColor;
    }

    /// <summary>Kapak değiştiğinde "Albüm kapağı" vurgusu seçiliyse ve ton gerçekten değiştiyse paleti yeniler.</summary>
    private void RefreshArtworkAccent()
    {
        if (preferences.Accent != AccentChoice.Artwork || highContrastAppearance) return;
        Color? applied = accentArtworkColor;
        bool sampledBefore = ReferenceEquals(accentArtworkSource, mediaArtwork);
        if (!sampledBefore && ArtworkAccentColor() != applied) ApplyPalette(preferences.Colors);
    }

    private void SetBrush(string key, Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        Resources[key] = brush;
    }

    private void WindowsColorsChanged(UISettings sender, object args) =>
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (windowsColors is not null && (preferences.Colors == ColorMode.Windows || preferences.Accent == AccentChoice.Windows))
                ApplyPalette(preferences.Colors);
        }));

    private void StopWatchingWindowsColors()
    {
        if (windowsColors is not null) windowsColors.ColorValuesChanged -= WindowsColorsChanged;
        windowsColors = null;
    }

    private static Color ToColor(Windows.UI.Color value) => Color.FromRgb(value.R, value.G, value.B);
}
