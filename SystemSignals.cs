using System;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using Windows.Devices.Enumeration;

namespace Kiyan;

/// <summary>Ekran parlaklığı değişikliklerini WMI olayıyla izler (dizüstü ve DDC/CI destekleyen bazı monitörler).</summary>
internal sealed class BrightnessWatcher : IDisposable
{
    private ManagementEventWatcher? watcher;
    internal event Action<int>? Changed;

    internal static int? Read()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(@"root\WMI", "SELECT CurrentBrightness FROM WmiMonitorBrightness");
            foreach (ManagementObject item in searcher.Get())
                using (item) return Convert.ToInt32(item["CurrentBrightness"]);
        }
        catch (Exception error) when (error is ManagementException or COMException or UnauthorizedAccessException) { }
        return null;
    }

    /// <summary>Dahili (dizüstü) ekranın parlaklığını ayarlar; WmiMonitorBrightnessMethods yoksa false.</summary>
    internal static bool Set(int percent)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(@"root\WMI", "SELECT * FROM WmiMonitorBrightnessMethods");
            foreach (ManagementObject item in searcher.Get())
                using (item)
                {
                    item.InvokeMethod("WmiSetBrightness", new object[] { (uint)1, (byte)Math.Clamp(percent, 0, 100) });
                    return true;
                }
        }
        catch (Exception error) when (error is ManagementException or COMException or UnauthorizedAccessException)
        {
            AppLog.Error("Dahili ekran parlaklığı ayarlanamadı", error);
        }
        return false;
    }

    internal bool Start()
    {
        try
        {
            watcher = new ManagementEventWatcher(new ManagementScope(@"root\WMI"),
                new EventQuery("SELECT * FROM WmiMonitorBrightnessEvent"));
            watcher.EventArrived += (_, args) =>
            {
                try { Changed?.Invoke(Convert.ToInt32(args.NewEvent["Brightness"])); }
                catch (Exception error) when (error is ManagementException or InvalidCastException or FormatException) { }
            };
            watcher.Start();
            return true;
        }
        catch (Exception error) when (error is ManagementException or COMException or UnauthorizedAccessException)
        {
            watcher?.Dispose();
            watcher = null;
            return false;
        }
    }

    public void Dispose()
    {
        try { watcher?.Stop(); } catch (Exception error) when (error is ManagementException or COMException) { }
        watcher?.Dispose();
        watcher = null;
    }
}

/// <summary>Windows'un Bluetooth cihazlar için yayımladığı pil yüzdesini okur.</summary>
internal static class BluetoothBattery
{
    private const string BatteryKey = "{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2";

    internal static async Task<int?> ForAsync(string endpointName)
    {
        string wanted = Core(endpointName);
        if (wanted.Length < 2) return null;
        try
        {
            var devices = await DeviceInformation.FindAllAsync("System.Devices.Present:=System.StructuredQueryType.Boolean#True",
                new[] { BatteryKey }, DeviceInformationKind.Device);
            foreach (var device in devices)
            {
                if (!device.Properties.TryGetValue(BatteryKey, out var value) || value is null) continue;
                string name = Core(device.Name);
                if (name.Length < 2 || !(name.Contains(wanted, StringComparison.OrdinalIgnoreCase)
                    || wanted.Contains(name, StringComparison.OrdinalIgnoreCase))) continue;
                int level = Convert.ToInt32(value);
                if (level is >= 0 and <= 100) return level;
            }
        }
        catch (Exception error) when (error is COMException or ArgumentException or InvalidCastException
            or UnauthorizedAccessException or FormatException) { }
        return null;
    }

    /// <summary>"Kulaklık (AirPods Pro) Stereo" gibi adlardan cihaz adını ayıklar.</summary>
    internal static string Core(string name)
    {
        int open = name.IndexOf('('), close = name.LastIndexOf(')');
        string core = open >= 0 && close > open ? name[(open + 1)..close] : name;
        foreach (string noise in new[] { "Hands-Free AG Audio", "Hands-Free", "Stereo", "Headphones", "Headset", "Kulaklık" })
            core = core.Replace(noise, "", StringComparison.OrdinalIgnoreCase);
        return core.Trim(' ', '-', '·');
    }
}

/// <summary>
/// Eski Windows sürümlerindeki ayrı ses açılır penceresini (NativeHWNDHost) gizler ve geri getirir.
/// Windows 11 24H2 ve sonrası bu pencereyi Explorer'ın genel XAML adasına taşıdığından orada desteklenmez.
/// </summary>
internal static class WindowsOsd
{
    private static IntPtr hidden;

    internal static IntPtr Find()
    {
        IntPtr host = IntPtr.Zero;
        while ((host = FindWindowEx(IntPtr.Zero, host, "NativeHWNDHost", null)) != IntPtr.Zero)
        {
            if (FindWindowEx(host, IntPtr.Zero, "DirectUIHWND", null) == IntPtr.Zero) continue;
            GetWindowThreadProcessId(host, out uint process);
            try
            {
                using var owner = System.Diagnostics.Process.GetProcessById((int)process);
                if (string.Equals(owner.ProcessName, "explorer", StringComparison.OrdinalIgnoreCase)) return host;
            }
            catch (Exception error) when (error is ArgumentException or InvalidOperationException) { }
        }
        return IntPtr.Zero;
    }

    internal static bool Supported => Find() != IntPtr.Zero;

    internal static bool Hide()
    {
        IntPtr host = Find();
        if (host == IntPtr.Zero) return false;
        hidden = host;
        ShowWindow(host, 6);
        return true;
    }

    internal static void Restore()
    {
        if (hidden == IntPtr.Zero) return;
        ShowWindow(hidden, 9);
        hidden = IntPtr.Zero;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string className, string? title);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr window, int command);
}
