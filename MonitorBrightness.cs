using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Threading;

namespace Kiyan;

internal sealed record ExternalMonitor(int Index, string Name, string Device, int Minimum, int Current, int Maximum,
    IntPtr Display, int PhysicalIndex, int Generation)
{
    internal int Percent => Maximum <= Minimum ? 0 : (int)Math.Round((Math.Clamp(Current, Minimum, Maximum) - Minimum) * 100.0 / (Maximum - Minimum));

    internal bool Matches(IntPtr display, string device, int physicalIndex, string name, int generation) =>
        Display == display && Device.Length > 0 && Device == device && PhysicalIndex == physicalIndex
        && Name == name && Generation == generation;
}

/// <summary>
/// Harici monitör parlaklığı DDC/CI ile (dxva2). Monitörün ekran menüsünde DDC/CI açık olmalı.
/// Dizüstü paneli WMI ile ayrıca ele alınır (BrightnessWatcher). DDC çağrıları yavaştır; arka planda çalıştırılır.
/// </summary>
internal static class MonitorBrightness
{
    private static int generation;
    internal static int Generation => Volatile.Read(ref generation);
    internal static void DisplaysChanged(object? sender, EventArgs args) => Interlocked.Increment(ref generation);

    private static string Label(PhysicalMonitor physical, string device) =>
        string.IsNullOrWhiteSpace(physical.Description) ? device : physical.Description.Trim();

    internal static readonly MonitorCatalog Catalog = new(ListAsync, () => Generation, () => Environment.TickCount64);

    internal static Task<IReadOnlyList<ExternalMonitor>> ListAsync() => Task.Run(List);

    internal static IReadOnlyList<ExternalMonitor> List()
    {
        var result = new List<ExternalMonitor>();
        int snapshot = Generation;
        int index = 0;
        foreach (var (monitor, device) in Monitors())
        {
            int slot = 0;
            foreach (var physical in Physical(monitor))
            {
                try
                {
                    if (GetMonitorBrightness(physical.Handle, out uint min, out uint current, out uint max) && max > min && max <= int.MaxValue && current <= int.MaxValue)
                        result.Add(new(index, Label(physical, device), device, (int)min, (int)current, (int)max, monitor, slot, snapshot));
                }
                finally { DestroyPhysicalMonitor(physical.Handle); }
                index++;
                slot++;
            }
        }
        return result;
    }

    internal static Task<bool> SetAsync(ExternalMonitor selected, int percent) => Task.Run(() =>
    {
        if (selected.Generation != Generation) return false;
        foreach (var (monitor, device) in Monitors())
        {
            if (monitor != selected.Display || device != selected.Device) continue;
            var physical = Physical(monitor);
            try
            {
                if ((uint)selected.PhysicalIndex >= physical.Length) return false;
                var candidate = physical[selected.PhysicalIndex];
                if (!selected.Matches(monitor, device, selected.PhysicalIndex, Label(candidate, device), Generation)
                    || !GetMonitorBrightness(candidate.Handle, out uint min, out _, out uint max)
                    || max <= min || min != selected.Minimum || max != selected.Maximum) return false;
                uint value = (uint)Math.Round(min + (max - min) * (Math.Clamp(percent, 0, 100) / 100.0));
                return selected.Generation == Generation && SetMonitorBrightness(candidate.Handle, value);
            }
            finally
            {
                foreach (var item in physical) DestroyPhysicalMonitor(item.Handle);
            }
        }
        return false;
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

/// <summary>Tepsi ve ekran sayfası aynı anda açılırsa tek DDC taraması paylaşılır. UI iş parçacığından çağrılır.</summary>
internal sealed class MonitorCatalog(Func<Task<IReadOnlyList<ExternalMonitor>>> read, Func<int> generation, Func<long> now)
{
    private Task<IReadOnlyList<ExternalMonitor>>? pending;
    private int version;
    private long started;

    internal bool IsCurrent(Task<IReadOnlyList<ExternalMonitor>> request) => pending == request && version == generation();
    internal void Forget() => pending = null;

    internal Task<IReadOnlyList<ExternalMonitor>> GetAsync()
    {
        if (pending is not null && IsCurrent(pending) && (!pending.IsCompleted || now() - started < 30000)) return pending;
        started = now();
        version = generation();
        return pending = ReadAsync();
    }

    private async Task<IReadOnlyList<ExternalMonitor>> ReadAsync()
    {
        try { return await read(); }
        catch (Exception error) when (error is ExternalException or InvalidOperationException or DllNotFoundException or EntryPointNotFoundException)
        {
            AppLog.Error("DDC/CI ekranları okunamadı", error);
            return [];
        }
    }
}
