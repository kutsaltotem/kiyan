using System;
using System.Drawing;

namespace Kiyan;

internal enum EdgeResponse { Balanced, Fast, Deliberate }

internal sealed class EdgeHover
{
    private long? entered;
    private long? left;
    private bool opened;
    private bool needsExit;

    internal bool IsOpen => opened;

    internal void Reset(bool waitForExit = false)
    {
        entered = null;
        left = null;
        opened = false;
        needsExit = waitForExit;
    }

    internal bool? Update(long now, bool atEdge, bool overPanel, EdgeResponse response = EdgeResponse.Balanced)
    {
        var (openDelay, closeDelay) = response switch
        {
            EdgeResponse.Fast => (120, 260),
            EdgeResponse.Deliberate => (400, 800),
            _ => (200, 450)
        };
        if (opened)
        {
            if (atEdge || overPanel) left = null;
            else if (now - (left ??= now) >= closeDelay)
            {
                Reset();
                return false;
            }
        }
        else if (!atEdge)
        {
            entered = null;
            needsExit = false;
        }
        else if (!needsExit && now - (entered ??= now) >= openDelay)
        {
            opened = true;
            return true;
        }
        return null;
    }

    internal static bool InZone(Rectangle screen, Rectangle work, Point point, DockEdge edge, double scale,
        int offset = 0, int inset = 8, double compactWidth = DockLayout.TopWidth, int zone = 4)
    {
        if (!screen.Contains(point)) return false;
        int depth = (int)Math.Ceiling(Math.Clamp(zone, 2, 16) * scale);
        if (edge is DockEdge.Top or DockEdge.Bottom)
        {
            bool atEdge = edge == DockEdge.Top ? work.Top == screen.Top && point.Y < screen.Top + depth
                : work.Bottom == screen.Bottom && point.Y >= screen.Bottom - depth;
            int width = (int)Math.Round(compactWidth * scale);
            int x = Native.Anchor(work.Left, work.Top, work.Right, work.Bottom, width, 0, inset, edge, offset).X;
            return atEdge && point.X >= x && point.X < x + width;
        }

        int span = (int)Math.Ceiling(DockLayout.SideHeight * scale);
        int center = Native.Anchor(work.Left, work.Top, work.Right, work.Bottom, 0, span, 0, edge, offset).Y + span / 2;
        int halfSpan = span / 2 + 1;
        return edge switch
        {
            DockEdge.Left => work.Left == screen.Left && point.X < screen.Left + depth &&
                Math.Abs(point.Y - center) <= halfSpan,
            DockEdge.Right => work.Right == screen.Right && point.X >= screen.Right - depth &&
                Math.Abs(point.Y - center) <= halfSpan,
            _ => false
        };
    }
}
