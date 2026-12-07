using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace Kiyan;

internal sealed class TimerState
{
    private readonly Func<TimeSpan> clock;
    private TimeSpan elapsed;
    private TimeSpan started;

    public TimerState(Func<TimeSpan>? clock = null)
    {
        Stopwatch stopwatch = Stopwatch.StartNew();
        this.clock = clock ?? (() => stopwatch.Elapsed);
    }

    public bool Running { get; private set; }
    public TimeSpan? Target { get; private set; }
    public List<TimeSpan> Laps { get; } = new();
    public TimeSpan Elapsed => elapsed + (Running ? clock() - started : TimeSpan.Zero);
    public TimeSpan Display => Target is { } target ? TimeSpan.FromTicks(Math.Max(0, (target - Elapsed).Ticks)) : Elapsed;

    public void SetMode(TimeSpan? target)
    {
        Target = target;
        Reset();
    }

    public void Toggle()
    {
        if (Running) Pause();
        else if (Target is null || Display > TimeSpan.Zero)
        {
            started = clock();
            Running = true;
        }
    }

    public void Tick()
    {
        if (Running && Target is { } target && Elapsed >= target)
        {
            elapsed = target;
            Running = false;
        }
    }

    public void Lap()
    {
        if (Target is null && Running && Laps.Count < 50) Laps.Add(Elapsed);
    }

    public void Reset()
    {
        Running = false;
        elapsed = TimeSpan.Zero;
        Laps.Clear();
    }

    private void Pause()
    {
        elapsed = Elapsed;
        Running = false;
        if (Target is { } target && elapsed > target) elapsed = target;
    }
}
