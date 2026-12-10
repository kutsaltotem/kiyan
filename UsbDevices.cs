using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace Kiyan;

/// <summary>Takılan/çıkarılan USB cihazının türü ve adı (fare, klavye, gamepad, kulaklık…).</summary>
internal sealed record UsbDevice(string InstanceId, string Name, string Kind);

/// <summary>
/// USB cihazı takıldı / çıkarıldı. Windows'un aygıt arayüzü bildirimini (GUID_DEVINTERFACE_USB_DEVICE) gizli bir ileti
/// penceresiyle dinler: sorgu döngüsü yoktur. Sürücü harfi alan bellekler ayrıca birim izleyicisinden bildirildiği için
/// burada atlanır; USB hub'ları da atlanır.
/// </summary>
internal sealed class UsbDeviceWatcher : System.Windows.Forms.NativeWindow, IDisposable
{
    private static readonly Guid UsbInterface = new("A5DCBF10-6530-11D2-901F-00C04FB951ED");
    private const int DeviceChange = 0x0219, Arrival = 0x8000, RemoveComplete = 0x8004, InterfaceType = 5;
    private readonly Action<UsbDevice, bool> changed;
    private readonly Dictionary<string, UsbDevice> known = new(StringComparer.OrdinalIgnoreCase);
    private IntPtr notification;

    internal UsbDeviceWatcher(Action<UsbDevice, bool> changed)
    {
        this.changed = changed;
        CreateHandle(new System.Windows.Forms.CreateParams { Parent = new IntPtr(-3) }); // HWND_MESSAGE
        var filter = new BroadcastInterface
        {
            Size = Marshal.SizeOf<BroadcastInterface>(), DeviceType = InterfaceType, ClassGuid = UsbInterface
        };
        IntPtr buffer = Marshal.AllocHGlobal(filter.Size);
        try
        {
            Marshal.StructureToPtr(filter, buffer, false);
            notification = RegisterDeviceNotification(Handle, buffer, 0);
        }
        finally { Marshal.FreeHGlobal(buffer); }
        if (notification == IntPtr.Zero) AppLog.Info("USB cihaz bildirimi kaydedilemedi");
        // Şu an takılı cihazların adları: çıkarılınca da adıyla bildirilebilsin.
        Task.Run(() =>
        {
            foreach (var device in Present()) lock (known) known[device.InstanceId] = device;
        });
    }

    protected override void WndProc(ref System.Windows.Forms.Message m)
    {
        if (m.Msg == DeviceChange && (m.WParam.ToInt32() is Arrival or RemoveComplete) && m.LParam != IntPtr.Zero
            && Marshal.ReadInt32(m.LParam, 4) == InterfaceType)
        {
            string path = Marshal.PtrToStringUni(m.LParam + 28) ?? "";
            bool arrived = m.WParam.ToInt32() == Arrival;
            string id = InstanceFromPath(path);
            if (id.Length > 0)
                Task.Run(async () =>
                {
                    UsbDevice? device;
                    if (arrived)
                    {
                        await Task.Delay(1200); // alt aygıtlar (fare, oyun kumandası) kurulsun
                        device = Describe(id);
                        if (device is not null) lock (known) known[id] = device;
                    }
                    else lock (known) { known.Remove(id, out device); device ??= new(id, "USB cihazı", "usb"); }
                    if (device is not null) changed(device, arrived);
                });
        }
        base.WndProc(ref m);
    }

    /// <summary>\\?\USB#VID_046D&amp;PID_C52B#seri#{guid} → USB\VID_046D&amp;PID_C52B\seri</summary>
    internal static string InstanceFromPath(string path)
    {
        string trimmed = path.StartsWith(@"\\?\", StringComparison.Ordinal) ? path[4..] : path;
        int guid = trimmed.LastIndexOf("#{", StringComparison.Ordinal);
        if (guid > 0) trimmed = trimmed[..guid];
        return trimmed.Replace('#', '\\');
    }

    private static IEnumerable<UsbDevice> Present()
    {
        var list = new List<UsbDevice>();
        try
        {
            using var search = new ManagementObjectSearcher("SELECT DeviceID FROM Win32_PnPEntity WHERE DeviceID LIKE 'USB\\\\VID%'");
            foreach (ManagementObject item in search.Get())
                using (item)
                    if (item["DeviceID"] is string id && Describe(id) is { } device) list.Add(device);
        }
        catch (Exception error) when (error is ManagementException or COMException) { }
        return list;
    }

    /// <summary>Cihazın gerçek adı (veri yolunun bildirdiği ürün adı) ve türü; hub, bellek ve tanımsız arayüzler için null.</summary>
    internal static UsbDevice? Describe(string instanceId)
    {
        try
        {
            string escaped = instanceId.Replace(@"\", @"\\").Replace("'", @"\'");
            using var search = new ManagementObjectSearcher($"SELECT * FROM Win32_PnPEntity WHERE DeviceID = '{escaped}'");
            using var item = search.Get().OfType<ManagementObject>().FirstOrDefault();
            if (item is null) return null;
            string service = item["Service"] as string ?? "";
            string pnpClass = item["PNPClass"] as string ?? "";
            if (service.StartsWith("usbhub", StringComparison.OrdinalIgnoreCase) || pnpClass.Equals("USB", StringComparison.OrdinalIgnoreCase) && service.Contains("hub", StringComparison.OrdinalIgnoreCase)
                || service is "USBSTOR" or "UASPStor") return null;
            if (instanceId.Contains("&MI_", StringComparison.OrdinalIgnoreCase)) return null; // bileşik cihazın arayüzü: ana cihaz yeter
            string name = BusName(item) ?? item["Name"] as string ?? "USB cihazı";
            string kind = Kind(instanceId, name, pnpClass);
            if (GamepadMaker(instanceId) is { } maker)
            {
                kind = "gamepad";
                // Bazı alıcılar ürün adı yerine "IDLE" gibi bir durum bildirir.
                if (name.Length < 6 || name.Equals("IDLE", StringComparison.OrdinalIgnoreCase) || name.StartsWith("USB ", StringComparison.OrdinalIgnoreCase))
                    name = maker;
            }
            return new(instanceId, Clean(name), kind);
        }
        catch (Exception error) when (error is ManagementException or COMException or InvalidOperationException) { return null; }
    }

    private static string? BusName(ManagementObject item)
    {
        try
        {
            var input = item.GetMethodParameters("GetDeviceProperties");
            input["devicePropertyKeys"] = new[] { "DEVPKEY_Device_BusReportedDeviceDesc" };
            using var output = item.InvokeMethod("GetDeviceProperties", input, null);
            if (output?["deviceProperties"] is ManagementBaseObject[] { Length: > 0 } props && props[0]["Data"] is string text
                && !string.IsNullOrWhiteSpace(text)) return text.Trim();
        }
        catch (Exception error) when (error is ManagementException or COMException or InvalidCastException) { }
        return null;
    }

    /// <summary>Alt aygıtların sınıfına bakarak tür: oyun kumandası, fare, klavye, ses, kamera.</summary>
    private static string Kind(string instanceId, string name, string pnpClass)
    {
        var classes = new List<string> { pnpClass };
        string vidPid = instanceId.Split('\\').ElementAtOrDefault(1) ?? "";
        if (vidPid.Length > 0)
        {
            try
            {
                using var search = new ManagementObjectSearcher($"SELECT PNPClass, Name FROM Win32_PnPEntity WHERE DeviceID LIKE '%{vidPid.Replace("'", "")}%'");
                foreach (ManagementObject child in search.Get())
                    using (child) classes.Add(((child["PNPClass"] as string) ?? "") + "|" + ((child["Name"] as string) ?? ""));
            }
            catch (Exception error) when (error is ManagementException or COMException) { }
        }
        string all = string.Join(";", classes) + ";" + name;
        if (Has(all, "XnaComposite", "XboxComposite", "game controller", "oyun denetleyicisi", "gamepad", "controller", "kumanda")) return "gamepad";
        if (Has(all, "Mouse|", "fare", "mouse")) return "mouse";
        if (Has(all, "Keyboard|", "klavye", "keyboard")) return "keyboard";
        if (Has(all, "AudioEndpoint", "MEDIA|", "headset", "kulaklık", "audio")) return "audio";
        if (Has(all, "Camera|", "Image|", "webcam", "kamera")) return "camera";
        if (Has(all, "Ports|", "serial", "COM")) return "serial";
        return "usb";

        static bool Has(string text, params string[] words) => words.Any(word => text.Contains(word, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Yalnız oyun kumandası yapan üreticiler (USB satıcı kodu).</summary>
    internal static string? GamepadMaker(string instanceId)
    {
        int at = instanceId.IndexOf("VID_", StringComparison.OrdinalIgnoreCase);
        if (at < 0 || instanceId.Length < at + 8) return null;
        return instanceId.Substring(at + 4, 4).ToUpperInvariant() switch
        {
            "2DC8" => "8BitDo kumanda", "054C" => "PlayStation kumandası", "057E" => "Nintendo kumandası", "0F0D" => "HORI kumanda",
            "24C6" => "PowerA kumanda", "0E6F" => "PDP kumanda", "2563" => "Oyun kumandası", "3537" => "GameSir kumanda", _ => null
        };
    }

    private static string Clean(string name) => name.Length > 26 ? name[..26] + "…" : name;

    public void Dispose()
    {
        if (notification != IntPtr.Zero) UnregisterDeviceNotification(notification);
        notification = IntPtr.Zero;
        DestroyHandle();
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct BroadcastInterface
    {
        public int Size, DeviceType, Reserved;
        public Guid ClassGuid;
        public short Name;
    }

    [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr RegisterDeviceNotification(IntPtr recipient, IntPtr filter, int flags);
    [DllImport("user32.dll")] private static extern bool UnregisterDeviceNotification(IntPtr handle);
}
