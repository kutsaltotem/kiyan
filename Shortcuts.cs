using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using Microsoft.Win32;

namespace Kiyan;

internal enum ShortcutKind { Application, Folder }

internal sealed class Shortcuts
{
    internal const int Count = 8;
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
        string name = Path.GetFileName(Path.TrimEndingDirectorySeparator(path));
        return name.Length == 0 ? path : name;
    }

    private static bool IsApplication(string path) => Path.GetExtension(path).ToLowerInvariant() is ".exe" or ".lnk";
}
