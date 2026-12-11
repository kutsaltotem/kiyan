using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Kiyan;

// Yeni seçenekler yalnızca sona eklenir: tercihler JSON'da sayı olarak saklanır.
internal enum AccentChoice { Mint, Blue, Violet, Amber, Rose, Windows, Artwork }

internal sealed record OverlayPalette(Color Ink, Color Surface, Color Outline, Color ControlFill,
    Color MutedInk, Color Accent, Color AccentInk)
{
    internal Color Seek { get; init; } = Color.FromRgb(0x2F, 0x8C, 0xFF);
    internal Color Selected { get; init; } = Color.FromRgb(0x2A, 0x2F, 0x3D);
    internal Color SeekTrack { get; init; } = Color.FromRgb(0x4A, 0x4B, 0x52);
    internal Color Danger { get; init; } = Color.FromRgb(0xFF, 0x7A, 0x7A);
    internal Color DangerFill { get; init; } = Color.FromRgb(0x3A, 0x16, 0x18);
    // Ekolayzer çubuklarının alt/üst gradyan renkleri. Koyu temada eski sabit mavi→nane gradyanı korunur.
    internal Color EqLow { get; init; } = Color.FromRgb(0x2F, 0x8C, 0xFF);
    internal Color EqHigh { get; init; } = Color.FromRgb(0x6F, 0xDD, 0xC0);

    internal static OverlayPalette Create(ColorMode mode, AccentChoice accent, bool highContrast,
        Color? systemBackground = null, Color? systemAccent = null, SurfaceStyle surface = SurfaceStyle.Black,
        Color? artworkAccent = null)
    {
        // Yüksek kontrastta sabit gri/kırmızı tonlar kullanılmaz; yalnızca sistem renkleri (düğme çerçevesi ayrıca çizilir).
        if (highContrast)
            return new(SystemColors.WindowTextColor, SystemColors.WindowColor, SystemColors.WindowTextColor,
                SystemColors.WindowColor, SystemColors.WindowTextColor, SystemColors.HighlightColor, SystemColors.HighlightTextColor)
            {
                Seek = SystemColors.HighlightColor, Selected = SystemColors.HighlightColor, SeekTrack = SystemColors.GrayTextColor,
                Danger = SystemColors.WindowTextColor, DangerFill = SystemColors.WindowColor,
                EqLow = SystemColors.HighlightColor, EqHigh = SystemColors.HighlightColor
            };

        bool light = mode == ColorMode.Light ||
            (mode == ColorMode.Windows && systemBackground is { } background && Luminance(background) > .45);
        var baseColors = light
            ? new OverlayPalette(Hex("#16181C"), Hex("#F4F4F6"), Hex("#C9CBD2"), Hex("#E3E4E9"),
                Hex("#50545E"), Hex("#147A62"), Colors.White)
            {
                // #0A5CC8: pano kayıt etiketi (10.5 DIP) ControlFill üstünde ≥4.5:1 kalır; eski #0A64D8 ≈4.3:1 idi.
                Seek = Hex("#0A5CC8"), Selected = Hex("#D6DAE6"),
                SeekTrack = Hex("#B8BBC4"), Danger = Hex("#B42323"), DangerFill = Hex("#F6D9D9"),
                // Sabit #6FDDC0 açık zeminde ≈1.5:1 kalıyordu; üst uç aşağıda ayarlanmış vurgu rengini alır.
                EqLow = Hex("#0A5CC8")
            }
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
            // Kapak yoksa veya kapakta belirgin renk yoksa varsayılan Nane kullanılır; kontrast aşağıda yine zorlanır.
            AccentChoice.Artwork when artworkAccent is { } sampled => Color.FromRgb(sampled.R, sampled.G, sampled.B),
            _ => baseColors.Accent
        };
        Color tone = AdjustForSurface(desired, baseColors.Surface, baseColors.ControlFill, light);
        var ink = Contrast(tone, baseColors.AccentInk) >= 4.5
            ? baseColors.AccentInk
            : Contrast(tone, Colors.Black) >= Contrast(tone, Colors.White) ? Colors.Black : Colors.White;
        return baseColors with { Accent = tone, AccentInk = ink, EqHigh = light ? tone : baseColors.EqHigh };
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
            if (Contrast(tone, surface) >= 4.5 && Contrast(tone, control) >= 4.5) return tone;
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

/// <summary>
/// Albüm kapağından tek bir vurgu tonu çıkarır. Kapak 12×12 piksele küçültülüp bir kez okunur;
/// sonuç resim nesnesine bağlı zayıf önbellekte tutulur, aynı kapak tekrar çözülmez.
/// </summary>
internal static class ArtworkAccent
{
    private const int Size = 12;
    private const int Buckets = 12;
    private static readonly ConditionalWeakTable<ImageSource, object> Cache = new();
    private static readonly object NoColor = new();

    internal static Color? Sample(ImageSource? artwork)
    {
        if (artwork is null) return null;
        if (Cache.TryGetValue(artwork, out var known)) return known is Color cached ? cached : null;
        Color? result = null;
        try { result = Pick(Read(artwork)); }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or NotSupportedException
            or IOException or COMException or OutOfMemoryException) { }
        Cache.AddOrUpdate(artwork, result is { } color ? color : NoColor);
        return result;
    }

    private static byte[] Read(ImageSource artwork)
    {
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
            context.DrawImage(artwork, new Rect(0, 0, Size, Size));
        var target = new RenderTargetBitmap(Size, Size, 96, 96, PixelFormats.Pbgra32);
        target.Render(visual);
        var pixels = new byte[Size * Size * 4];
        target.CopyPixels(pixels, Size * 4, 0);
        return pixels;
    }

    /// <summary>Doygun ve çok karanlık olmayan piksellerden en baskın renk tonu grubunun ortalaması; gri kapakta null.</summary>
    internal static Color? Pick(byte[] pixels)
    {
        var weight = new double[Buckets];
        var red = new double[Buckets];
        var green = new double[Buckets];
        var blue = new double[Buckets];
        for (int i = 0; i + 3 < pixels.Length; i += 4)
        {
            byte alpha = pixels[i + 3];
            if (alpha < 128) continue;
            double b = pixels[i] * 255.0 / alpha, g = pixels[i + 1] * 255.0 / alpha, r = pixels[i + 2] * 255.0 / alpha;
            double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
            if (max < 30) continue;
            double saturation = (max - min) / max;
            if (saturation < .22) continue;
            double hue = max == min ? 0 : max == r ? (g - b) / (max - min) : max == g ? 2 + (b - r) / (max - min) : 4 + (r - g) / (max - min);
            int bucket = (int)((hue < 0 ? hue + 6 : hue) / 6 * Buckets) % Buckets;
            double w = saturation * (.35 + max / 255);
            weight[bucket] += w;
            red[bucket] += r * w; green[bucket] += g * w; blue[bucket] += b * w;
        }
        int best = 0;
        for (int i = 1; i < Buckets; i++) if (weight[i] > weight[best]) best = i;
        // Belirgin renk taşıyan piksel sayısı çok azsa kapak "renksiz" sayılır.
        if (weight[best] < 2.5) return null;
        static byte Channel(double value) => (byte)Math.Round(Math.Clamp(value, 0, 255));
        return Color.FromRgb(Channel(red[best] / weight[best]), Channel(green[best] / weight[best]), Channel(blue[best] / weight[best]));
    }
}
