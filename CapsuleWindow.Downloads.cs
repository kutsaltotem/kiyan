using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace Kiyan;

/// <summary>
/// Tarayıcı indirmeleri: İndirilenler klasöründeki geçici dosyalar (.crdownload Edge/Chrome, .part Firefox, .partial)
/// büyüdükçe “indiriliyor · boyut · hız”; gerçek ada dönüşünce “indirme bitti”.
/// </summary>
public partial class CapsuleWindow
{
    private static readonly string[] PartialExtensions = [".crdownload", ".part", ".partial", ".download"];
    private FileSystemWatcher? downloadWatcher;
    private readonly DispatcherTimer downloadTimer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1) };
    private readonly Dictionary<string, (long Size, DateTime Seen)> downloads = new(StringComparer.OrdinalIgnoreCase);

    internal static string DownloadsFolder =>
        SHGetKnownFolderPath(new Guid("374de290-123f-4565-9164-39c4925e467b"), 0, IntPtr.Zero, out var path) == 0 && path is not null
            ? path : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");

    private void InitializeDownloads()
    {
        downloadTimer.Tick += (_, _) => SampleDownloads();
        Loaded += (_, _) => UpdateDownloadWatcher();
        Closed += (_, _) => { downloadTimer.Stop(); downloadWatcher?.Dispose(); };
    }

    private void UpdateDownloadWatcher()
    {
        bool wanted = preferences.BrowserDownloads && !IsDemo && Directory.Exists(DownloadsFolder);
        if (!wanted) { downloadWatcher?.Dispose(); downloadWatcher = null; downloadTimer.Stop(); ClearActivity("download"); return; }
        if (downloadWatcher is not null) return;
        try
        {
            downloadWatcher = new FileSystemWatcher(DownloadsFolder) { NotifyFilter = NotifyFilters.FileName | NotifyFilters.Size, EnableRaisingEvents = true };
            downloadWatcher.Created += (_, e) => Dispatcher.BeginInvoke(new Action(() => { if (IsPartial(e.FullPath)) Track(e.FullPath); }));
            downloadWatcher.Renamed += (_, e) => Dispatcher.BeginInvoke(new Action(() => Renamed(e.OldFullPath, e.FullPath)));
        }
        catch (Exception error) when (error is IOException or ArgumentException or UnauthorizedAccessException)
        {
            AppLog.Error("İndirilenler klasörü izlenemedi", error);
            downloadWatcher = null;
        }
    }

    internal static bool IsPartial(string path) => PartialExtensions.Any(ext => path.EndsWith(ext, StringComparison.OrdinalIgnoreCase));

    private void Track(string path)
    {
        downloads[path] = (0, DateTime.Now);
        downloadTimer.Start();
    }

    private void Renamed(string oldPath, string newPath)
    {
        if (IsPartial(newPath)) { Track(newPath); downloads.Remove(oldPath); return; }
        if (!downloads.Remove(oldPath) && !IsPartial(oldPath)) return;
        if (downloads.Count == 0) { downloadTimer.Stop(); ClearActivity("download"); }
        string name = Path.GetFileName(newPath);
        ShowNotice(Glyphs.Download, Loc.T("İndirme bitti") + " · " + (name.Length > 28 ? name[..28] + "…" : name) + Loc.T(" · tıkla: göster"),
            milliseconds: 4500, onClick: () =>
            {
                try { System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{newPath}\""); }
                catch (System.ComponentModel.Win32Exception error) { AppLog.Error("İndirme gösterilemedi", error); }
                Expand(false);
            });
    }

    private void SampleDownloads()
    {
        long totalSpeed = 0, totalSize = 0;
        foreach (var path in downloads.Keys.ToList())
        {
            if (!File.Exists(path)) { downloads.Remove(path); continue; }
            long size;
            try { size = new FileInfo(path).Length; }
            catch (IOException) { continue; }
            var (previous, seen) = downloads[path];
            double seconds = Math.Max(.5, (DateTime.Now - seen).TotalSeconds);
            totalSpeed += (long)Math.Max(0, (size - previous) / seconds);
            totalSize += size;
            downloads[path] = (size, DateTime.Now);
        }
        if (downloads.Count == 0) { downloadTimer.Stop(); ClearActivity("download"); return; }
        string first = Path.GetFileNameWithoutExtension(downloads.Keys.First());
        SetActivity(new("download", Glyphs.Download, $"{totalSpeed / 1048576d:0.#} MB/s",
            Loc.T("İndiriliyor") + $" · {(first.Length > 22 ? first[..22] + "…" : first)}" + (downloads.Count > 1 ? $" +{downloads.Count - 1}" : "")
            + $" · {totalSize / 1048576d:0} MB · {totalSpeed / 1048576d:0.#} MB/s", 8));
    }
}
