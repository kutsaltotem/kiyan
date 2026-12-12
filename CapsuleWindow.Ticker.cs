using System;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace Kiyan;

public partial class CapsuleWindow
{
    // Saniyelik sayaç: açık panelde zaman çizgisini, kapalı kapsülde kalan süreyi ve boştaki bileşeni akıcı günceller.
    private readonly DispatcherTimer ticker = new(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1) };
    private PlaybackClock playbackClock;
    private long cpuIdle, cpuTotal;
    private int cpuPercent = -1;

    private void InitializeTicker()
    {
        ticker.Tick += (_, _) => Tick();
        IsVisibleChanged += (_, _) => UpdateTicker();
        Closed += (_, _) => ticker.Stop();
    }

    private void UpdateTicker() => ticker.IsEnabled = !test && IsVisible &&
        (isPlaying && trackDuration > 0 || expanded && wideMediaApplied || preferences.IdleInfo is IdleWidget.Battery or IdleWidget.Cpu or IdleWidget.Memory && !hasMedia);

    private void Tick()
    {
        if (preferences.IdleInfo == IdleWidget.Cpu) SampleCpu();
        if (isPlaying && trackDuration > 0 && expanded && !Timeline.IsMouseCaptureWithin)
            Timeline.Value = Math.Clamp(EstimatedPosition, 0, trackDuration);
        if (!expanded) UpdateHeaderText();
        else if (wideMediaApplied && (IdleDash.IsVisible || MiddleInfo.IsVisible || LyricNext.IsVisible)) UpdateWideExtras();
    }

    /// <summary>Son okumadan bu yana geçen süreyle tahmini konum.</summary>
    internal double EstimatedPosition => playbackClock.At(Environment.TickCount64);

    internal string? CompactTrackTime => preferences.CompactTrackTime && isPlaying && trackDuration > 0
        ? "-" + FormatTime(Math.Max(0, trackDuration - Math.Clamp(EstimatedPosition, 0, trackDuration))) : null;

    /// <summary>Boştaki kapsül bileşeninin metni; saat dışındaki seçenekler için.</summary>
    internal string? IdleWidgetText()
    {
        switch (preferences.IdleInfo)
        {
            case IdleWidget.Battery:
                var power = System.Windows.Forms.SystemInformation.PowerStatus;
                if (power.BatteryChargeStatus.HasFlag(System.Windows.Forms.BatteryChargeStatus.NoSystemBattery)
                    || power.BatteryLifePercent is < 0 or > 1) return Loc.T("Pil yok · AC güç");
                int level = (int)Math.Round(power.BatteryLifePercent * 100);
                return (power.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Online ? Loc.T("Şarjda") : Loc.T("Pil")) + $"  %{level}";
            case IdleWidget.Cpu:
                if (cpuPercent < 0) SampleCpu();
                return cpuPercent < 0 ? "CPU" : $"CPU  %{cpuPercent}";
            case IdleWidget.Memory:
                var status = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
                return GlobalMemoryStatusEx(ref status) ? $"RAM  %{status.Load} · {(status.Total - status.Available) / 1073741824d:0.#}/{status.Total / 1073741824d:0} GB" : "RAM";
            default:
                return null;
        }
    }

    private void SampleCpu()
    {
        if (!GetSystemTimes(out var idle, out var kernel, out var user)) return;
        long idleNow = idle.Value, totalNow = kernel.Value + user.Value;
        if (cpuTotal > 0 && totalNow > cpuTotal)
            cpuPercent = (int)Math.Round(Math.Clamp(100.0 * (1 - (double)(idleNow - cpuIdle) / (totalNow - cpuTotal)), 0, 100));
        cpuIdle = idleNow;
        cpuTotal = totalNow;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct FileTime { public uint Low; public uint High; public readonly long Value => (long)High << 32 | Low; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        public uint Length, Load;
        public ulong Total, Available, TotalPage, AvailablePage, TotalVirtual, AvailableVirtual, AvailableExtended;
    }

    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemTimes(out FileTime idle, out FileTime kernel, out FileTime user);
}
