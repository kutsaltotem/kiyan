using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Microsoft.Win32;

namespace Kiyan;

/// <summary>
/// Yönetici izni gerektirmeyen kullanıcı kurulumu: %LOCALAPPDATA%\Programs\Kiyan, Başlat menüsü ve masaüstü kısayolu,
/// Ayarlar › Uygulamalar listesinde kaldırma girdisi. Yalnızca geçerli kullanıcıyı etkiler.
/// </summary>
internal static class Installer
{
    internal const string AppName = "Kiyan";
    private const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Kiyan";

    internal static string InstallFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", AppName);
    internal static string InstalledExe => Path.Combine(InstallFolder, "Kiyan.exe");
    private static string StartMenuShortcut => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.Programs), AppName + ".lnk");
    private static string DesktopShortcut => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), AppName + ".lnk");

    internal static bool RunningInstalled => Environment.ProcessPath is { } exe &&
        string.Equals(Path.GetFullPath(exe), Path.GetFullPath(InstalledExe), StringComparison.OrdinalIgnoreCase);

    internal static bool IsInstalled => File.Exists(InstalledExe) && File.Exists(StartMenuShortcut);
    internal static bool HasDesktopShortcut => File.Exists(DesktopShortcut);

    /// <summary>Paketi kurulum klasörüne kopyalar, kısayolları ve kaldırma girdisini yazar.</summary>
    internal static string? Install(bool desktopShortcut = true)
    {
        string source = Path.GetFullPath(AppContext.BaseDirectory);
        string target = Path.GetFullPath(InstallFolder + Path.DirectorySeparatorChar);
        if (!File.Exists(Path.Combine(source, "Kiyan.exe"))) return "Kiyan.exe bulunamadı";
        try
        {
            if (!string.Equals(source.TrimEnd('\\'), target.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
            {
                StopInstalledCopies();
                Directory.CreateDirectory(target);
                foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
                {
                    string relative = Path.GetRelativePath(source, file);
                    if (relative.EndsWith(".pdb", StringComparison.OrdinalIgnoreCase)) continue;
                    string destination = Path.Combine(target, relative);
                    Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                    File.Copy(file, destination, overwrite: true);
                }
                // Eski çok dosyalı kurulumdan kalan, yeni pakette olmayan çalışma zamanı dosyalarını kaldır (yalnız bu kurulum klasöründe).
                var fresh = Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories)
                    .Select(file => Path.GetRelativePath(source, file)).ToHashSet(StringComparer.OrdinalIgnoreCase);
                foreach (var stale in Directory.EnumerateFiles(target, "*", SearchOption.AllDirectories)
                    .Where(file => Path.GetExtension(file).ToLowerInvariant() is ".dll" or ".json" or ".pdb" or ".exe"
                        && !fresh.Contains(Path.GetRelativePath(target, file))).ToList())
                {
                    try { File.Delete(stale); } catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
                }
            }
            WriteShortcut(StartMenuShortcut);
            if (desktopShortcut) WriteShortcut(DesktopShortcut);
            WriteUninstallEntry(target);
            if (Startup.IsEnabled()) Startup.Apply(true, InstalledExe);
            return null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Security.SecurityException
            or System.Runtime.InteropServices.COMException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
        {
            return error.Message;
        }
    }

    /// <summary>Kısayolları, kaldırma ve başlangıç girdilerini siler; kurulum klasörünü Kiyan kapandıktan sonra temizler.</summary>
    internal static void Uninstall(bool removeSettings)
    {
        TryDelete(StartMenuShortcut);
        TryDelete(DesktopShortcut);
        try { Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, throwOnMissingSubKey: false); }
        catch (Exception error) when (error is UnauthorizedAccessException or System.Security.SecurityException) { }
        Startup.Apply(false);
        var folders = new System.Collections.Generic.List<string>();
        if (Directory.Exists(InstallFolder)) folders.Add(InstallFolder);
        if (removeSettings)
            folders.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppName));
        if (folders.Count == 0) return;
        // Çalışan exe kendi klasörünü silemez; kısa bir bekleme sonrası ayrı bir komut temizler.
        string commands = string.Join(" & ", folders.Select(folder => $"rmdir /s /q \"{folder}\""));
        Process.Start(new ProcessStartInfo("cmd.exe", $"/d /c timeout /t 2 /nobreak >nul & {commands}")
        {
            CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath()
        });
    }

    private static void StopInstalledCopies()
    {
        int self = Environment.ProcessId;
        foreach (var process in Process.GetProcessesByName(AppName))
        {
            try
            {
                if (process.Id == self || process.MainModule?.FileName is not { } file ||
                    !string.Equals(Path.GetFullPath(file), Path.GetFullPath(InstalledExe), StringComparison.OrdinalIgnoreCase)) continue;
                process.CloseMainWindow();
                if (!process.WaitForExit(3000)) { process.Kill(); process.WaitForExit(3000); }
            }
            catch (Exception error) when (error is InvalidOperationException or System.ComponentModel.Win32Exception) { }
            finally { process.Dispose(); }
        }
        Thread.Sleep(200);
    }

    private static void WriteShortcut(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var type = Type.GetTypeFromProgID("WScript.Shell") ?? throw new IOException("WScript.Shell yok");
        dynamic shell = Activator.CreateInstance(type)!;
        try
        {
            dynamic link = shell.CreateShortcut(path);
            link.TargetPath = InstalledExe;
            link.WorkingDirectory = InstallFolder;
            link.IconLocation = InstalledExe + ",0";
            link.Description = "Kiyan · Windows 11 medya adası";
            link.Save();
            System.Runtime.InteropServices.Marshal.FinalReleaseComObject(link);
        }
        finally { System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shell); }
    }

    private static void WriteUninstallEntry(string folder)
    {
        using var key = Registry.CurrentUser.CreateSubKey(UninstallKey, writable: true);
        key.SetValue("DisplayName", AppName);
        key.SetValue("DisplayVersion", SettingsHost.Version);
        key.SetValue("Publisher", "Kiyan");
        key.SetValue("DisplayIcon", InstalledExe + ",0");
        key.SetValue("InstallLocation", folder.TrimEnd('\\'));
        key.SetValue("UninstallString", $"\"{InstalledExe}\" --uninstall");
        key.SetValue("NoModify", 1, RegistryValueKind.DWord);
        key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        key.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture));
        long bytes = Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Sum(file => new FileInfo(file).Length);
        key.SetValue("EstimatedSize", (int)Math.Min(int.MaxValue, bytes / 1024), RegistryValueKind.DWord);
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
    }
}
