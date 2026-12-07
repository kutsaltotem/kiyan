using System;
using System.Windows;
using System.Windows.Interop;

namespace Kiyan;

internal sealed class HorizontalTabScroll
{
    internal const int Message = 0x020E;
    private const int WheelDelta = 120, GesturePause = 180;
    private int previousTime, previousDirection, accumulated;
    private bool switched;

    internal void Reset() => previousDirection = 0;

    internal int Step(int delta, int time)
    {
        int direction = Math.Sign(delta);
        if (direction == 0) return 0;
        if (direction != previousDirection || unchecked((uint)(time - previousTime)) >= GesturePause)
        {
            previousDirection = direction;
            accumulated = 0;
            switched = false;
        }
        previousTime = time;
        if (switched) return 0;
        accumulated += Math.Abs(delta);
        if (accumulated < WheelDelta) return 0;
        switched = true;
        return direction;
    }

    internal static Point Position(MSG message)
    {
        long coordinates = message.lParam.ToInt64();
        return new Point(unchecked((short)coordinates), unchecked((short)(coordinates >> 16)));
    }

    internal static int Delta(MSG message) => unchecked((short)(message.wParam.ToInt64() >> 16));
}
