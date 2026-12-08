using System;
using System.Windows;
using System.Windows.Media;

namespace Kiyan;

internal enum AccentChoice { Mint, Blue, Violet, Amber, Rose, Windows }

internal sealed record OverlayPalette(Color Ink, Color Surface, Color Outline, Color ControlFill,
    Color MutedInk, Color Accent, Color AccentInk)
{
    internal Color Seek { get; init; } = Color.FromRgb(0x2F, 0x8C, 0xFF);
    internal Color Selected { get; init; } = Color.FromRgb(0x2A, 0x2F, 0x3D);

    internal static OverlayPalette Create(ColorMode mode, AccentChoice accent, bool highContrast,
        Color? systemBackground = null, Color? systemAccent = null, SurfaceStyle surface = SurfaceStyle.Black)
    {
        if (highContrast)
            return new(SystemColors.WindowTextColor, SystemColors.WindowColor, SystemColors.WindowTextColor,
                SystemColors.WindowColor, SystemColors.WindowTextColor, SystemColors.HighlightColor, SystemColors.HighlightTextColor)
            { Seek = SystemColors.HighlightColor, Selected = SystemColors.HighlightColor };

        bool light = mode == ColorMode.Light ||
            (mode == ColorMode.Windows && systemBackground is { } background && Luminance(background) > .45);
        var baseColors = light
            ? new OverlayPalette(Hex("#16181C"), Hex("#F4F4F6"), Hex("#C9CBD2"), Hex("#E3E4E9"),
                Hex("#50545E"), Hex("#147A62"), Colors.White) { Seek = Hex("#0A64D8"), Selected = Hex("#D6DAE6") }
            : new OverlayPalette(Hex("#F5F5F7"), Hex("#000000"), Hex("#1F2024"), Hex("#1B1C20"),
                Hex("#A3A5AD"), Hex("#6FDDC0"), Hex("#06281F")) { Seek = Hex("#2F8CFF"), Selected = Hex("#2A2F3D") };
        if (!light && surface != SurfaceStyle.Black)
        {
            var (fill, control, outline) = surface switch
            {
                SurfaceStyle.Graphite => ("#141518", "#222329", "#2A2C33"),
                SurfaceStyle.Glass => ("#101418", "#1D242B", "#2C3640"),
                SurfaceStyle.Rose => ("#1A0E13", "#2A1820", "#3A2230"),
                SurfaceStyle.Lavender => ("#120F1D", "#211C30", "#2E2842"),
                SurfaceStyle.Peach => ("#1B120C", "#2B1E15", "#3B2A1E"),
                _ => ("#1D0F18", "#2E1926", "#402235")
            };
            baseColors = baseColors with { Surface = Hex(fill), ControlFill = Hex(control), Outline = Hex(outline) };
        }
        Color desired = accent switch
        {
            AccentChoice.Blue => Hex(light ? "#235C99" : "#7FB8FF"),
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
