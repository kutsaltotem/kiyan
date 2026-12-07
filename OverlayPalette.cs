using System;
using System.Windows;
using System.Windows.Media;

namespace Kiyan;

internal enum AccentChoice { Mint, Blue, Violet, Amber, Rose, Windows }

internal sealed record OverlayPalette(Color Ink, Color Surface, Color Outline, Color ControlFill,
    Color MutedInk, Color Accent, Color AccentInk)
{
    internal static OverlayPalette Create(ColorMode mode, AccentChoice accent, bool highContrast,
        Color? systemBackground = null, Color? systemAccent = null)
    {
        if (highContrast)
            return new(SystemColors.WindowTextColor, SystemColors.WindowColor, SystemColors.WindowTextColor,
                SystemColors.WindowColor, SystemColors.WindowTextColor, SystemColors.HighlightColor, SystemColors.HighlightTextColor);

        bool light = mode == ColorMode.Light ||
            (mode == ColorMode.Windows && systemBackground is { } background && Luminance(background) > .45);
        var baseColors = light
            ? new OverlayPalette(Hex("#183233"), Hex("#F0F6F3"), Hex("#799A96"), Hex("#D8E8E3"),
                Hex("#3D6160"), Hex("#176D5B"), Colors.White)
            : new OverlayPalette(Hex("#EAF2F3"), Hex("#12191C"), Hex("#33494B"), Hex("#253439"),
                Hex("#A1B9B9"), Hex("#95E1C8"), Hex("#132821"));
        Color desired = accent switch
        {
            AccentChoice.Blue => Hex(light ? "#235C99" : "#9CC9FC"),
            AccentChoice.Violet => Hex(light ? "#7242A0" : "#D9B7F6"),
            AccentChoice.Amber => Hex(light ? "#854908" : "#F6CF84"),
            AccentChoice.Rose => Hex(light ? "#993F61" : "#F5AECA"),
            AccentChoice.Windows when systemAccent is { } requested => Color.FromRgb(requested.R, requested.G, requested.B),
            _ => baseColors.Accent
        };
        Color tone = AdjustForSurface(desired, baseColors.Surface, baseColors.ControlFill, light);
        var ink = Contrast(tone, baseColors.AccentInk) >= 4.5
            ? baseColors.AccentInk
            : Contrast(tone, Colors.Black) >= Contrast(tone, Colors.White) ? Colors.Black : Colors.White;
        return baseColors with { Accent = tone, AccentInk = ink };
    }

    internal static double Contrast(Color first, Color second)
    {
        double a = Luminance(first), b = Luminance(second);
        return (Math.Max(a, b) + .05) / (Math.Min(a, b) + .05);
    }

    private static Color AdjustForSurface(Color requested, Color surface, Color control, bool light)
    {
        int target = light ? 0 : 255;
        for (int step = 0; step <= 100; step++)
        {
            byte Mix(byte channel) => (byte)Math.Round(channel + (target - channel) * step / 100.0);
            Color tone = Color.FromRgb(Mix(requested.R), Mix(requested.G), Mix(requested.B));
            if (Contrast(tone, surface) >= 4.5 && Contrast(tone, control) >= 3) return tone;
        }
        return light ? Colors.Black : Colors.White;
    }

    private static double Luminance(Color color)
    {
        static double Linear(byte channel)
        {
            double value = channel / 255.0;
            return value <= .04045 ? value / 12.92 : Math.Pow((value + .055) / 1.055, 2.4);
        }
        return .2126 * Linear(color.R) + .7152 * Linear(color.G) + .0722 * Linear(color.B);
    }

    private static Color Hex(string value) => (Color)ColorConverter.ConvertFromString(value);
}
