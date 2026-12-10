using System;
using System.Collections.Generic;
using System.Linq;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using Microsoft.Win32;

namespace Kiyan;

internal enum ShortcutKind { Application, Folder }

internal sealed class Shortcuts
{
    internal const int Count = 10;
    internal const int DefaultSlots = 3;

    internal static string? Pick(ShortcutKind kind)
    {
        if (kind == ShortcutKind.Folder)
        {
            var folder = new OpenFolderDialog { Title = "Kısayol için klasör seç" };
            return Show(folder) ? folder.FolderName : null;
        }

        var app = new OpenFileDialog
        {
            Title = "Kısayol için uygulama seç",
            Filter = "Uygulamalar ve Windows kısayolları (*.exe;*.lnk)|*.exe;*.lnk",
            CheckFileExists = true,
            DereferenceLinks = false
        };
        return Show(app) ? app.FileName : null;
    }

    /// <summary>
    /// Seçim penceresini Kiyan'a bağlı açar: Kiyan hep en üstte durduğu için sahipsiz pencere onun arkasında kalıyor,
    /// Kiyan da pencere açıkken tıklanmadığından donmuş gibi görünüyordu. Sahipli pencere her zaman Kiyan'ın önündedir.
    /// </summary>
    private static bool Show(Microsoft.Win32.CommonDialog dialog)
    {
        return Dialogs.Show(dialog);
    }

    internal static bool IsAllowed(string path) => Path.IsPathFullyQualified(path)
        && path.Length >= 3 && char.IsAsciiLetter(path[0]) && path[1] == ':';

    internal static bool Exists(string path, ShortcutKind kind) => IsAllowed(path)
        && (kind == ShortcutKind.Folder ? Directory.Exists(path) : IsApplication(path) && File.Exists(path));

    internal static string? Launch(string path, Action<string> start)
    {
        if (!Exists(path, ShortcutKind.Folder) && !Exists(path, ShortcutKind.Application))
            return "Hedef bulunamadı. Kısayolu yeniden seçebilirsin.";

        try { start(path); }
        catch (Exception error) when (error is Win32Exception or InvalidOperationException or UnauthorizedAccessException)
        {
            return "Windows bu kısayolu açamadı.";
        }
        return null;
    }

    internal static void Start(string path)
    {
        using var process = Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }

    internal static string Label(string path)
    {
        // Hızlı seçimdeki uygulamalar kendi adıyla (ör. explorer.exe → Dosya Gezgini); diğerleri uzantısız dosya adıyla.
        foreach (var (popularName, popularPath) in Popular())
            if (string.Equals(popularPath, path, StringComparison.OrdinalIgnoreCase)) return Loc.T(popularName);
        string name = Path.GetFileName(Path.TrimEndingDirectorySeparator(path));
        if (Path.GetExtension(name).ToLowerInvariant() is ".lnk" or ".exe") name = Path.GetFileNameWithoutExtension(name);
        return name.Length == 0 ? path : name;
    }

    /// <summary>
    /// Hızlı seçim: bu bilgisayarda kurulu popüler uygulamalar (Başlat menüsü kısayollarından) ve Windows araçları,
    /// en fazla 10 tane. Liste her bilgisayarda kurulu olana göre kendiliğinden oluşur; tek tıkla yuvaya atanır.
    /// </summary>
    internal static IReadOnlyList<(string Name, string Path)> Popular()
    {
        if (popular is not null) return popular;
        string[] apps =
        [
            "Google Chrome", "Microsoft Edge", "Firefox", "Brave", "Opera GX", "Spotify", "Discord", "Steam", "Visual Studio Code",
            "Obsidian", "Notion", "Telegram", "WhatsApp", "Slack", "Zoom", "OBS Studio", "VLC media player", "Epic Games Launcher",
            "EA", "NVIDIA App", "LocalSend", "DaVinci Resolve"
        ];
        string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        (string, string)[] tools =
        [
            ("Dosya Gezgini", Path.Combine(windows, "explorer.exe")),
            ("Terminal", Path.Combine(local, @"Microsoft\WindowsApps\wt.exe")),
            ("Görev Yöneticisi", Path.Combine(windows, @"System32\Taskmgr.exe")),
            ("Hesap Makinesi", Path.Combine(windows, @"System32\calc.exe")),
            ("Not Defteri", Path.Combine(windows, @"System32\notepad.exe")),
        ];
        var links = new List<string>();
        foreach (var root in new[] { Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu) })
        {
            try { links.AddRange(Directory.EnumerateFiles(Path.Combine(root, "Programs"), "*.lnk", SearchOption.AllDirectories)); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        }
        var found = new List<(string, string)>();
        foreach (var app in apps)
        {
            if (links.FirstOrDefault(link => Path.GetFileNameWithoutExtension(link).Equals(app, StringComparison.OrdinalIgnoreCase)) is { } link)
                found.Add((app, link));
            if (found.Count == 6) break;
        }
        // Kalan yerleri Windows araçları doldurur (uygulama azsa daha çok araç).
        foreach (var tool in tools)
        {
            if (found.Count >= Count) break;
            if (File.Exists(tool.Item2)) found.Add(tool);
        }
        return popular = found;
    }

    private static IReadOnlyList<(string Name, string Path)>? popular;

    private static bool IsApplication(string path) => Path.GetExtension(path).ToLowerInvariant() is ".exe" or ".lnk";
}
