using System.Windows;

namespace Kiyan;

internal enum TopShape { Capsule, Notch }

internal readonly record struct DockLayout(double Width, double Height, double HeaderHeight, double Inset,
    CornerRadius Corners, bool HasGrip, bool HasNotch, bool HasThinLine = false, bool Vertical = false)
{
    internal const double SideHeight = 96;
    internal const double TopWidth = 236;
    internal const double ExpandedWidth = 340;
    internal const double ExpandedHeight = 206;
    internal const double SideLineWidth = 14;
    internal const double SideLineHeight = 120;

    internal static DockLayout For(DockEdge edge, TopShape shape, bool expanded, bool thinLine = false, bool notice = false)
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
            if (expanded)
                return new(ExpandedWidth, ExpandedHeight, 0, notch ? 0 : 8,
                    notch ? new CornerRadius(0, 0, 26, 26) : new CornerRadius(26), false, notch);
            return new(TopWidth, notch ? 42 : 46, notch ? 40 : 44, notch ? 0 : 8,
                notch ? new CornerRadius(0, 0, 24, 24) : new CornerRadius(23), false, notch);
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
