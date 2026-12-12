using System;
using System.IO;
using System.Collections.Generic;
using System.Text;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace Kiyan;

/// <summary>USB / çıkarılabilir sürücü takıldı-çıkarıldı bildirimi, güvenli çıkarma ve Windows “Rahatsız Etmeyin” durumu.</summary>
public partial class CapsuleWindow
{
    private ManagementEventWatcher? volumeWatcher;
    private UsbDeviceWatcher? usbWatcher;
    private readonly DispatcherTimer focusTimer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(5) };

    private void InitializeDevices()
    {
        focusTimer.Tick += (_, _) => CheckFocus();
        Loaded += (_, _) => UpdateDeviceWatchers();
        Closed += (_, _) => { focusTimer.Stop(); StopVolumeWatcher(); usbWatcher?.Dispose(); usbWatcher = null; };
    }

    private void UpdateDeviceWatchers()
    {
        if (IsDemo) return;
        if (preferences.UsbNotice && volumeWatcher is null)
        {
            try
            {
                volumeWatcher = new ManagementEventWatcher(new WqlEventQuery("SELECT * FROM Win32_VolumeChangeEvent WHERE EventType = 2 OR EventType = 3"));
                volumeWatcher.EventArrived += (_, e) =>
                {
                    string drive = (e.NewEvent["DriveName"] as string ?? "").TrimEnd('\\');
                    int type = Convert.ToInt32(e.NewEvent["EventType"]);
                    Dispatcher.BeginInvoke(new Action(() => AnnounceVolume(drive, type == 2)));
                };
                volumeWatcher.Start();
            }
            catch (Exception error) when (error is ManagementException or COMException or UnauthorizedAccessException)
            {
                AppLog.Error("USB izleyicisi başlatılamadı", error);
                volumeWatcher = null;
            }
        }
        else if (!preferences.UsbNotice) StopVolumeWatcher();
        if (preferences.UsbNotice && usbWatcher is null)
            usbWatcher = new UsbDeviceWatcher((device, arrived) => Dispatcher.BeginInvoke(new Action(() => AnnounceUsbDevice(device, arrived))));
        else if (!preferences.UsbNotice) { usbWatcher?.Dispose(); usbWatcher = null; }
        focusTimer.IsEnabled = preferences.FocusNotice;
        if (!focusTimer.IsEnabled) ClearActivity("focus");
    }

    private void StopVolumeWatcher()
    {
        try { volumeWatcher?.Stop(); } catch (ManagementException) { }
        volumeWatcher?.Dispose();
        volumeWatcher = null;
    }

    internal void AnnounceVolume(string drive, bool arrived)
    {
        if (drive.Length == 0) return;
        if (!arrived) { ShowNotice(Glyphs.Usb, Loc.T("Sürücü çıkarıldı") + $" · {drive}", milliseconds: 2500); return; }
        string label = drive;
        try
        {
            var info = new DriveInfo(drive);
            if (info.IsReady)
                label = $"{drive} {(info.VolumeLabel.Length > 0 ? info.VolumeLabel : Loc.T("Sürücü"))} · {info.TotalSize / 1e9:0.#} GB";
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException) { }
        ShowNotice(Glyphs.Usb, Loc.T("Takıldı") + " · " + label + Loc.T(" · tıkla: aç"), milliseconds: 4500, onClick: () =>
        {
            try { System.Diagnostics.Process.Start("explorer.exe", drive + "\\"); }
            catch (System.ComponentModel.Win32Exception error) { AppLog.Error("Sürücü açılamadı", error); }
            Expand(false);
        });
    }

    /// <summary>Fare, klavye, oyun kumandası gibi USB cihazı takıldı / çıkarıldı.</summary>
    internal void AnnounceUsbDevice(UsbDevice device, bool arrived)
    {
        string kind = device.Kind switch
        {
            "gamepad" => Loc.T("Oyun kumandası"), "mouse" => Loc.T("Fare"), "keyboard" => Loc.T("Klavye"),
            "audio" => Loc.T("Ses cihazı"), "camera" => Loc.T("Kamera"), _ => "USB"
        };
        ShowNotice(Glyphs.Usb, kind + " " + (arrived ? Loc.T("bağlandı") : Loc.T("çıkarıldı")) + " · " + device.Name, milliseconds: 3000);
    }

    /// <summary>Çıkarılabilir sürücüler (tepsi menüsündeki “Güvenli çıkar” için).</summary>
    internal sealed record RemovableVolume(string Root, string Label, string Id)
    {
        internal bool Matches(string? current) => Id.Length > 0 && string.Equals(Id, current, StringComparison.OrdinalIgnoreCase);
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetVolumeNameForVolumeMountPoint(string root, StringBuilder volume, uint size);

    private static string? VolumeId(string root)
    {
        var buffer = new StringBuilder(64);
        return GetVolumeNameForVolumeMountPoint(root, buffer, (uint)buffer.Capacity) ? buffer.ToString() : null;
    }

    internal static IReadOnlyList<RemovableVolume> RemovableDrives()
    {
        var result = new List<RemovableVolume>();
        DriveInfo[] drives;
        try { drives = DriveInfo.GetDrives(); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return result; }
        foreach (var drive in drives)
        {
            try
            {
                if (drive.DriveType != DriveType.Removable || !drive.IsReady || VolumeId(drive.Name) is not { } id) continue;
                string label = drive.VolumeLabel;
                if (id == VolumeId(drive.Name)) result.Add(new(drive.Name, label, id));
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        }
        return result;
    }

    /// <summary>Explorer'ın “Çıkar” komutunu yalnız menüde seçilen birime gönderir.</summary>
    internal void EjectDrive(RemovableVolume volume)
    {
        if (IsDemo || closing) return;
        string drive = volume.Root.TrimEnd('\\');
        if (!volume.Matches(VolumeId(volume.Root)))
        {
            ShowNotice(Glyphs.Usb, Loc.T("Sürücü değişti. Menüyü yeniden aç."), milliseconds: 3000);
            return;
        }
        try
        {
            var type = Type.GetTypeFromProgID("Shell.Application");
            if (type is null) return;
            dynamic shell = Activator.CreateInstance(type)!;
            try
            {
                dynamic item = shell.Namespace(17).ParseName(volume.Root);
                if (!volume.Matches(VolumeId(volume.Root))) return;
                item.InvokeVerb("Eject");
            }
            finally { Marshal.FinalReleaseComObject(shell); }
            ShowNotice(Glyphs.Usb, Loc.T("Güvenli çıkarılıyor") + $" · {drive}", milliseconds: 2500);
        }
        catch (Exception error) when (error is COMException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException or InvalidCastException)
        {
            AppLog.Error("Sürücü çıkarılamadı", error);
        }
    }

    private int lastFocusState;

    private void CheckFocus()
    {
        if (SHQueryUserNotificationState(out int state) != 0) return;
        ApplyFocusState(state);
    }

    /// <summary>
    /// 4 sunum modu, 6 sessiz saatler / Rahatsız Etmeyin. 2 (“meşgul”) ve 3 (tam ekran D3D) yalnızca tam ekran pencere
    /// (oyun, video, NVIDIA katmanı) anlamına gelir; Rahatsız Etmeyin sayılmaz.
    /// </summary>
    internal void ApplyFocusState(int state)
    {
        bool quiet = state is 4 or 6;
        bool wasQuiet = lastFocusState is 4 or 6;
        lastFocusState = state;
        if (quiet) SetActivity(new("focus", Glyphs.Moon, "DND", state == 4 ? Loc.T("Sunum modu") : Loc.T("Rahatsız Etmeyin açık"), 1));
        else ClearActivity("focus");
        if (quiet && !wasQuiet) ShowNotice(Glyphs.Moon, Loc.T("Rahatsız Etmeyin açık"), milliseconds: 2200);
        else if (!quiet && wasQuiet) ShowNotice(Glyphs.Moon, Loc.T("Rahatsız Etmeyin kapandı"), milliseconds: 2200);
    }

    [DllImport("shell32.dll")] private static extern int SHQueryUserNotificationState(out int state);
}
