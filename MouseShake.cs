using System;
using System.Drawing;

namespace Kiyan;

internal enum ShakeSensitivity { Off, Low, Normal, High }

internal sealed class MouseShake
{
    private long? started;
    private long lastStroke;
    private long cooldownUntil;
    private Point origin;
    private int extremeX;
    private int direction;
    private int turns;

    internal void Reset() => started = null;

    internal bool Sample(Point point, long now, ShakeSensitivity sensitivity)
    {
        if (sensitivity == ShakeSensitivity.Off || now < cooldownUntil) return false;
        if (started is not { } beginning || now - beginning > 750 || now - lastStroke > 260 ||
            Math.Abs(point.Y - origin.Y) > 48)
        {
            started = lastStroke = now;
            origin = point;
            extremeX = point.X;
            direction = turns = 0;
            return false;
        }

        int minimum = sensitivity switch
        {
            ShakeSensitivity.Low => 105,
            ShakeSensitivity.High => 42,
            _ => 70
        };
        int delta = point.X - extremeX;
        int next = Math.Sign(delta);
        if (next == direction && next != 0)
        {
            extremeX = point.X;
            return false;
        }
        if (Math.Abs(delta) < minimum) return false;

        lastStroke = now;
        extremeX = point.X;
        if (direction != 0) turns++;
        direction = next;
        if (turns < 3) return false;

        cooldownUntil = now + 1000;
        Reset();
        return true;
    }
}
