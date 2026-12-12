using System.Windows;

namespace Kiyan;

internal enum TopShape { Capsule, Notch }

internal readonly record struct DockLayout(double Width, double Height, double HeaderHeight, double Inset,
    CornerRadius Corners, bool HasGrip, bool HasNotch, bool HasThinLine = false, bool Vertical = false)
{
    internal const double SideHeight = 96;
    internal const double TopWidth = 224;
    internal const double NoticeWidth = 320;
    internal const double CapsuleHeight = 34;
    internal const double NotchHeight = 32;
    internal const double ExpandedWidth = 340;
    internal const double ExpandedHeight = 228;
    /// <summary>Üst/alt kenarda medya sekmesinin tek satırlık geniş ada boyutu.</summary>
    internal const double WideWidth = 720;
    internal const double WideHeight = 156; // 64 px kapak için (2.3 panel düzeni)
    internal const double WideTimerWidth = WideWidth; // sekme düğmeleri yerinden kaymasın diye genişlik sabit
    internal const double WideTimerHeight = 140;
    internal const double WideClipWidth = WideWidth;
    internal const double WideClipHeight = 300;
    internal const double WideLaunchWidth = WideWidth;
    internal const double WideLaunchHeight = 150;
    internal const double SideLineWidth = 14;
    internal const double SideLineHeight = 120;

    internal static bool FitsWide(int availablePixels, double dpiScale, double uiScale) =>
        System.Math.Round(WideWidth * uiScale * dpiScale) <= availablePixels;

    internal static DockLayout For(DockEdge edge, TopShape shape, bool expanded, bool thinLine = false, bool notice = false,
        Size? wide = null)
    {
        if (notice && !expanded)
        {
            if (edge is DockEdge.Top or DockEdge.Bottom) thinLine = false;
            else return new(TopWidth, 46, 44, 8, new CornerRadius(23), false, false);
        }
        if (edge is DockEdge.Top or DockEdge.Bottom)
        {
            if (thinLine && !expanded) return new(148, 24, 24, 2, new CornerRadius(0), false, false, true);
            bool notch = edge == DockEdge.Top && shape == TopShape.Notch;
            // Bildirim: metin sığsın diye kapsül geçici olarak genişler (Dynamic Edge gibi).
            if (notice && !expanded)
                return new(NoticeWidth, notch ? NotchHeight : CapsuleHeight, notch ? NotchHeight - 2 : CapsuleHeight - 2, notch ? 0 : 8,
                    notch ? new CornerRadius(0, 0, 16, 16) : new CornerRadius(CapsuleHeight / 2), false, notch);
            if (expanded)
                return new(wide?.Width ?? ExpandedWidth, wide?.Height ?? ExpandedHeight, 0, notch ? 0 : 8,
                    notch ? new CornerRadius(0, 0, 26, 26) : new CornerRadius(wide is null ? 26 : 30), false, notch);
            return new(TopWidth, notch ? NotchHeight : CapsuleHeight, notch ? NotchHeight - 2 : CapsuleHeight - 2, notch ? 0 : 8,
                notch ? new CornerRadius(0, 0, 16, 16) : new CornerRadius(CapsuleHeight / 2), false, notch);
        }

        if (thinLine && !expanded)
            return new(SideLineWidth, SideLineHeight, SideLineHeight, 0, new CornerRadius(0), false, false, true, true);
        double inner = expanded ? 24 : 20;
        double outer = expanded ? 14 : 10;
        CornerRadius corners = edge == DockEdge.Left
            ? new(outer, inner, inner, outer)
            : new(inner, outer, outer, inner);
        return new(expanded ? ExpandedWidth : 44, expanded ? ExpandedHeight : SideHeight, expanded ? 0 : SideHeight - 2,
            8, corners, !expanded, false);
    }
}
