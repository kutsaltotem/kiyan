using System;
using System.Runtime.InteropServices;

namespace Kiyan;

internal interface IAudioPeak : IDisposable
{
    double? Read();
}

internal sealed class WindowsAudioPeak : IAudioPeak
{
    private IMeter? meter;
    private long rebindAt;

    public double? Read()
    {
        long now = Environment.TickCount64;
        try
        {
            if (now >= rebindAt || rebindAt == 0)
            {
                ReleaseMeter();
                rebindAt = now + 2_000;
                meter = WindowsAudio.OpenEndpoint<IMeter>();
            }

            if (meter is null) return null;
            meter.GetPeakValue(out float peak);
            return float.IsFinite(peak) ? Math.Clamp(peak, 0, 1) : null;
        }
        catch (Exception error) when (error is COMException or InvalidCastException)
        {
            ReleaseMeter();
            return null;
        }
    }

    public void Dispose()
    {
        ReleaseMeter();
        rebindAt = 0;
    }

    private void ReleaseMeter()
    {
        if (meter is null) return;
        Marshal.ReleaseComObject(meter);
        meter = null;
    }

    [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMeter
    {
        void GetPeakValue(out float peak);
    }
}

internal sealed class DemoAudioPeak : IAudioPeak
{
    internal double? Value { get; set; } = 0.62;
    public double? Read() => Value;
    public void Dispose() { }
}
