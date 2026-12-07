using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using Windows.UI.ViewManagement;

namespace Kiyan;

public partial class CapsuleWindow
{
    private UISettings? windowsColors;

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

        var palette = OverlayPalette.Create(mode, selection, contrast, background, accentColor);
        SetBrush("Ink", palette.Ink);
        SetBrush("Surface", palette.Surface);
        SetBrush("Outline", palette.Outline);
        SetBrush("ControlFill", palette.ControlFill);
        SetBrush("MutedInk", palette.MutedInk);
        SetBrush("Accent", palette.Accent);
        SetBrush("AccentInk", palette.AccentInk);
        SetBrush("ButtonOutline", contrast ? SystemColors.WindowTextColor : Colors.Transparent);
        Foreground = (Brush)Resources["Ink"];
        UpdateArtworkWash();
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
