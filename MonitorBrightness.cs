using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace Kiyan;

internal sealed record ExternalMonitor(int Index, string Name, string Device, int Minimum, int Current, int Maximum)
{
    internal int Percent => Maximum <= Minimum ? 0 : (int)Math.Round((Current - Minimum) * 100.0 / (Maximum - Minimum));
}

/// <summary>
/// Harici monitör parlaklığı DDC/CI ile (dxva2). Monitörün ekran menüsünde DDC/CI açık olmalı.
/// Dizüstü paneli WMI ile ayrıca ele alınır (BrightnessWatcher). DDC çağrıları yavaştır; arka planda çalıştırılır.
/// </summary>
internal static class MonitorBrightness
{
    internal static Task<IReadOnlyList<ExternalMonitor>> ListAsync() => Task.Run(List);

    internal static IReadOnlyList<ExternalMonitor> List()
    {
        var result = new List<ExternalMonitor>();
        int index = 0;
        foreach (var (monitor, device) in Monitors())
        {
            foreach (var physical in Physical(monitor))
            {
                try
                {
                    if (GetMonitorBrightness(physical.Handle, out uint min, out uint current, out uint max) && max > min)
                        result.Add(new(index, physical.Description.Trim().Length > 0 ? physical.Description.Trim() : device, device, (int)min, (int)current, (int)max));
                }
                finally { DestroyPhysicalMonitor(physical.Handle); }
                index++;
            }
        }
        return result;
    }

    internal static Task<bool> SetAsync(int index, int percent) => Task.Run(() =>
    {
        int seen = 0;
        bool done = false;
        foreach (var (monitor, _) in Monitors())
            foreach (var physical in Physical(monitor))
            {
                try
                {
                    if (seen++ == index && GetMonitorBrightness(physical.Handle, out uint min, out _, out uint max))
                        done = SetMonitorBrightness(physical.Handle, (uint)Math.Round(min + (max - min) * Math.Clamp(percent, 0, 100) / 100.0));
                }
                finally { DestroyPhysicalMonitor(physical.Handle); }
            }
        return done;
    });

    private static List<(IntPtr Monitor, string Device)> Monitors()
    {
        var list = new List<(IntPtr, string)>();
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (monitor, _, _, _) =>
        {
            var info = new MonitorInfoEx { Size = Marshal.SizeOf<MonitorInfoEx>() };
            list.Add((monitor, GetMonitorInfo(monitor, ref info) ? info.Device : ""));
            return true;
        }, IntPtr.Zero);
        return list;
    }

    private static PhysicalMonitor[] Physical(IntPtr monitor)
    {
        if (!GetNumberOfPhysicalMonitorsFromHMONITOR(monitor, out uint count) || count == 0) return [];
        var physical = new PhysicalMonitor[count];
        return GetPhysicalMonitorsFromHMONITOR(monitor, count, physical) ? physical : [];
    }

    private delegate bool MonitorEnum(IntPtr monitor, IntPtr dc, IntPtr rect, IntPtr data);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct PhysicalMonitor
    {
        public IntPtr Handle;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MonitorInfoEx
    {
        public int Size;
        public int L1, T1, R1, B1, L2, T2, R2, B2;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device;
    }

    [DllImport("user32.dll")] private static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonitorEnum callback, IntPtr data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfoEx info);
    [DllImport("dxva2.dll")] private static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr monitor, out uint count);
    [DllImport("dxva2.dll", CharSet = CharSet.Unicode)] private static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr monitor, uint count, [Out] PhysicalMonitor[] monitors);
    [DllImport("dxva2.dll")] private static extern bool DestroyPhysicalMonitor(IntPtr monitor);
    [DllImport("dxva2.dll")] private static extern bool GetMonitorBrightness(IntPtr monitor, out uint minimum, out uint current, out uint maximum);
    [DllImport("dxva2.dll")] private static extern bool SetMonitorBrightness(IntPtr monitor, uint value);
}
