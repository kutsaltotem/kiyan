using System;
using System.Linq;
using System.Windows;
using System.Windows.Threading;

namespace Kiyan;

public partial class CapsuleWindow
{
    private TrayIcon? tray;
    private Track? lastTrack;

    internal bool OverlayHidden => hiddenByGesture;
    internal bool LockedOpen => pinned && expanded;
    internal bool MediaAvailable => lastTrack is { CanToggle: true } || lastTrack is { Sources: > 0 };
    internal bool MediaPlaying => isPlaying;
    internal string CurrentDisplay => Display().DeviceName;

    private void InitializeTray()
    {
        Loaded += (_, _) =>
        {
            if (IsDemo || tray is not null) return;
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged += MonitorBrightness.DisplaysChanged;
            try { tray = new TrayIcon(this); }
            catch (Exception error) when (error is InvalidOperationException or System.ComponentModel.Win32Exception) { tray = null; }
            if (tray is not null && !preferences.TrayHintShown)
                Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
                {
                    tray?.Hint(Loc.T("Kiyan burada"), Loc.T("Ayarlar, gizle/göster ve çıkış için bildirim alanındaki Kiyan simgesini kullan."));
                    SetPreferences(preferences with { TrayHintShown = true });
                }));
        };
        Closed += (_, _) =>
        {
            if (!IsDemo) Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= MonitorBrightness.DisplaysChanged;
            mirror?.Close();
            tray?.Dispose();
            tray = null;
        };
    }

    internal void ToggleLockOpen()
    {
        if (LockedOpen) { SetPinned(false); Expand(false); return; }
        PreviewPanel();
        SetPinned(true);
    }

    internal void SendMedia(MediaAction action) => _ = ChangeAsync(() => media.SendAsync(action));

    private CameraMirrorWindow? mirror;
    internal bool MirrorOpen => mirror is not null;

    /// <summary>Kamera aynasını adanın yanında açar / kapatır.</summary>
    internal void ToggleMirror()
    {
        if (mirror is not null) { mirror.Close(); return; }
        if (!IsVisible || closing) return;
        mirror = new CameraMirrorWindow();
        mirror.Closed += (_, _) => mirror = null;
        mirror.SourceInitialized += (_, _) => PlaceMirror();
        mirror.Show();
    }

    private void PlaceMirror()
    {
        if (mirror is null || handle == IntPtr.Zero || !Native.WindowBounds(handle, out var bounds)) return;
        var window = new System.Windows.Interop.WindowInteropHelper(mirror).Handle;
        Native.PlaceAdjacent(window, AvailableWorkArea(System.Windows.Forms.Screen.FromHandle(handle)), bounds,
            preferences.Edge, mirror.Width, mirror.Height, Native.DpiScale(handle), 8);
    }

    /// <summary>Harici monitör parlaklığı (DDC/CI) ve Kiyan parlaklık göstergesi.</summary>
    internal async System.Threading.Tasks.Task SetMonitorBrightnessAsync(ExternalMonitor monitor, int percent)
    {
        if (IsDemo) return;
        bool done = await MonitorBrightness.SetAsync(monitor, percent);
        MonitorBrightness.Catalog.Forget();
        if (!done)
        {
            AppLog.Info($"DDC/CI parlaklık ayarlanamadı: {monitor.Name}");
            ShowNotice(Glyphs.Sun, Loc.T("Parlaklık değişmedi. Ekranı yeniden seç."), milliseconds: 3500);
            return;
        }
        if (preferences.BrightnessOsd && !expanded) ShowNotice(Glyphs.Sun, Loc.T("Parlaklık") + $"  %{percent}", percent);
    }

    internal void SetStartup(bool enable)
    {
        if (!IsDemo) Startup.Apply(enable);
        SetPreferences(preferences with { LaunchAtStartup = enable });
    }

    /// <summary>Kiyan'ı kullanıcı klasörüne kurar, kısayolları oluşturur ve kurulu kopyaya geçer.</summary>
    internal void InstallApp()
    {
        if (IsDemo) return;
        if (Installer.RunningInstalled)
        {
            string? repair = Installer.Install();
            Dialogs.Message(repair is null ? Loc.T("Başlat menüsü ve masaüstü kısayolları yenilendi.") : repair, "Kiyan",
                MessageBoxButton.OK, repair is null ? MessageBoxImage.Information : MessageBoxImage.Warning);
            settingsWindow?.Refresh();
            return;
        }
        string? error = Installer.Install();
        if (error is not null)
        {
            Dialogs.Message(Loc.T("Kurulum tamamlanamadı: ") + error, "Kiyan", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Installer.InstalledExe, "--replace")
        {
            UseShellExecute = false, WorkingDirectory = Installer.InstallFolder
        });
        Close();
    }

    internal void UninstallApp()
    {
        if (IsDemo) return;
        var answer = Dialogs.Message(Loc.T("Kiyan bu bilgisayardan kaldırılsın mı? Başlat menüsü ve masaüstü kısayolları, başlangıç girdisi ve kurulum klasörü silinir.\n\nAyarlarını da silmek için Evet, ayarları saklamak için Hayır seç."),
            "Kiyan", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
        if (answer == MessageBoxResult.Cancel) return;
        Installer.Uninstall(removeSettings: answer == MessageBoxResult.Yes);
        Close();
    }

    /// <summary>İkinci kopya açılmak istendiğinde (ör. Başlat menüsünden) ayarları öne getirir.</summary>
    internal void BringToFront()
    {
        if (hiddenByGesture) ToggleOverlayVisibility();
        OpenSettings();
    }
}
