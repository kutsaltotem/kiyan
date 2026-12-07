using System.Windows;

namespace Kiyan;

internal enum TopShape { Capsule, Notch }

internal readonly record struct DockLayout(double Width, double Height, double HeaderHeight, double Inset,
    CornerRadius Corners, bool HasGrip, bool HasNotch)
{
    internal const double SideHeight = 96;
    internal const double TopWidth = 236;

    internal static DockLayout For(DockEdge edge, TopShape shape, bool expanded)
    {
        if (edge is DockEdge.Top or DockEdge.Bottom)
        {
            bool notch = edge == DockEdge.Top && shape == TopShape.Notch;
            return new(expanded ? 404 : TopWidth, expanded ? 255 : notch ? 42 : 46,
                !expanded && notch ? 40 : 44, notch ? 0 : 8,
                notch ? new CornerRadius(0, 0, 24, 24) : new CornerRadius(23), false, notch);
        }

        double inner = expanded ? 23 : 20;
        double outer = expanded ? 14 : 10;
        CornerRadius corners = edge == DockEdge.Left
            ? new(outer, inner, inner, outer)
            : new(inner, outer, outer, inner);
        return new(expanded ? 404 : 44, expanded ? 255 : SideHeight, expanded ? 44 : SideHeight - 2,
            8, corners, !expanded, false);
    }
}
