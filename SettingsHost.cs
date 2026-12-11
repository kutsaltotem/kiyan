using System;
using System.Linq;
using System.Windows;
using Screen = System.Windows.Forms.Screen;

namespace Kiyan;

/// <summary>Ayarlar penceresinin kapsüle eriştiği dar arayüz.</summary>
internal sealed class SettingsHost(CapsuleWindow window)
{
    internal OverlayPreferences Preferences => window.Preferences;
    internal void Set(OverlayPreferences value) => window.SetPreferences(value);
    internal void Update(Func<OverlayPreferences, OverlayPreferences> change) => window.SetPreferences(change(window.Preferences));
    internal bool IsDemo => window.IsDemo;
    internal bool CanCaptureClipboard => window.CanCaptureClipboard;
    internal bool HotkeyUnavailable => window.HotkeyUnavailable;
    internal string? ShortcutPath(int index) => window.ShortcutPath(index);
    internal void AssignShortcut(int index, ShortcutKind kind) => window.AssignShortcut(index, kind);
    internal void RemoveShortcut(int index) => window.UpdateShortcut(index, null);
    internal void SetShortcut(int index, string path) => window.UpdateShortcut(index, path);

    /// <summary>Boş yuvaları popüler uygulamalarla doldurur ve yuva sayısını yetecek kadar artırır.</summary>
    internal void FillPopularShortcuts()
    {
        var popular = Shortcuts.Popular().Select(p => p.Path)
            .Where(path => !Enumerable.Range(0, Shortcuts.Count).Any(i => string.Equals(window.ShortcutPath(i), path, StringComparison.OrdinalIgnoreCase))).ToList();
        int slot = 0, last = -1;
        foreach (var path in popular)
        {
            while (slot < Shortcuts.Count && window.ShortcutPath(slot) is not null) slot++;
            if (slot >= Shortcuts.Count) break;
            window.UpdateShortcut(slot, path);
            last = slot;
        }
        int used = Enumerable.Range(0, Shortcuts.Count).Where(i => window.ShortcutPath(i) is not null).DefaultIfEmpty(-1).Max() + 1;
        if (used > Preferences.LaunchSlots) Update(o => o with { LaunchSlots = used });
    }
    internal void ClearClipboard() => window.ClearClipShelf();
    internal void Quit() { AppLog.Info("Ayarlar penceresinden kapatıldı"); window.Close(); }
    internal void BackupSettings()
    {
        var dialog = new Microsoft.Win32.SaveFileDialog { Title = Loc.T("Kiyan ayarlarını yedekle"), FileName = $"kiyan-ayarlar-{DateTime.Now:yyyyMMdd}.json", Filter = "JSON (*.json)|*.json" };
        if (!Dialogs.Show(dialog)) return;
        try { Preferences.Save(dialog.FileName); AppLog.Info("Ayarlar yedeklendi"); }
        catch (Exception error) when (error is System.IO.IOException or UnauthorizedAccessException) { Dialogs.Message(error.Message, "Kiyan"); }
    }
    internal void RestoreSettings()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog { Title = Loc.T("Kiyan ayarlarını geri yükle"), Filter = "JSON (*.json)|*.json" };
        if (!Dialogs.Show(dialog)) return;
        var restored = OverlayPreferences.Load(dialog.FileName);
        Set(restored with { WelcomeShown = true, TrayHintShown = true });
        AppLog.Info("Ayarlar yedekten geri yüklendi");
    }
    internal static void OpenLogs()
    {
        System.IO.Directory.CreateDirectory(AppLog.Folder);
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(AppLog.Folder) { UseShellExecute = true });
    }
    internal static string ResourceUsage()
    {
        using var self = System.Diagnostics.Process.GetCurrentProcess();
        double minutes = Math.Max(.1, (DateTime.Now - self.StartTime).TotalMinutes);
        double cpu = self.TotalProcessorTime.TotalMinutes / minutes / Environment.ProcessorCount * 100;
        return $"RAM {self.WorkingSet64 / 1048576} MB · " + (Loc.Language == UiLanguage.English ? "average CPU" : "ortalama CPU") + $" %{cpu:0.0} · {self.Threads.Count} " + (Loc.Language == UiLanguage.English ? "threads" : "iş parçacığı");
    }
    internal void SetMonitorBrightness(int index, string name, int percent) =>
        window.Dispatcher.BeginInvoke(new Action(async () => await window.SetMonitorBrightnessAsync(index, name, percent)));
    internal string? PiHost => window.PiHost;
    internal string? SleepyHost => window.SleepyHost;
    internal void InstallApp() => window.Dispatcher.BeginInvoke(new Action(window.InstallApp));
    internal void UninstallApp() => window.Dispatcher.BeginInvoke(new Action(window.UninstallApp));
    internal void KeyboardMode() => window.Dispatcher.BeginInvoke(new Action(() => window.RequestKeyboardMode(Native.Foreground)));
    internal void Preview() => window.PreviewPanel();
    internal static bool OsdHideSupported => WindowsOsd.Supported;
    internal string DropFolder => window.DropFolder;
    internal static bool RadarHasToken => MusicRadar.HasToken;
    internal void SetStartup(bool enable)
    {
        if (!IsDemo) Startup.Apply(enable);
        Update(o => o with { LaunchAtStartup = enable });
    }
    internal void SaveRadarToken(string token) { if (!IsDemo && token.Trim().Length > 0) MusicRadar.SaveToken(token); Update(o => o); }
    internal void ClearRadarToken() { if (!IsDemo) MusicRadar.ClearToken(); Update(o => o); }
    internal void RadarNow() => window.Dispatcher.BeginInvoke(new Action(() =>
    {
        window.PreviewPanel();
        window.RadarButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
    }));
    internal void Restart()
    {
        if (IsDemo || Environment.ProcessPath is not { } exe) return;
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe) { UseShellExecute = false });
        window.Close();
    }
    internal void PreviewHeadphones() => window.Dispatcher.BeginInvoke(new Action(() =>
        window.ShowNotice(Glyphs.Headphones, "Bağlandı · Örnek kulaklık · %76", milliseconds: 3200, battery: 76)));
    internal void PickDropFolder()
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog { Title = "Bırakma alanı klasörünü seç", InitialDirectory = window.DropFolder };
        if (Dialogs.Show(dialog)) Update(o => o with { DropFolder = dialog.FolderName });
    }

    internal string CurrentMonitor => (Screen.AllScreens.FirstOrDefault(screen => screen.DeviceName == Preferences.Monitor)
        ?? Screen.PrimaryScreen ?? Screen.AllScreens[0]).DeviceName;

    internal static string Version =>
        typeof(SettingsHost).Assembly.GetName().Version is { } version ? $"{version.Major}.{version.Minor}.{version.Build}" : "2.0.0";
}
