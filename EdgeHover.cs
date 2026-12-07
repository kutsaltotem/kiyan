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

    internal static bool InZone(Rectangle screen, Rectangle work, Point point, DockEdge edge, double scale)
    {
        if (!screen.Contains(point)) return false;
        int depth = (int)Math.Ceiling(4 * scale);
        int halfSpan = (int)Math.Ceiling((edge == DockEdge.Top ? DockLayout.TopWidth : DockLayout.SideHeight) / 2 * scale);
        return edge switch
        {
            DockEdge.Left => work.Left == screen.Left && point.X < screen.Left + depth &&
                Math.Abs(point.Y - (work.Top + work.Height / 2)) <= halfSpan,
            DockEdge.Right => work.Right == screen.Right && point.X >= screen.Right - depth &&
                Math.Abs(point.Y - (work.Top + work.Height / 2)) <= halfSpan,
            _ => work.Top == screen.Top && point.Y < screen.Top + depth &&
                Math.Abs(point.X - (work.Left + work.Width / 2)) <= halfSpan
        };
    }
}
