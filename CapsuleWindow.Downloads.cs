using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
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
    private readonly Dictionary<string, DownloadSample> downloads = new(StringComparer.OrdinalIgnoreCase);

    // Dosya büyürken her yazma için UI kuyruğuna ayrı olay bırakma.
    private ConcurrentDictionary<string, byte> observed = new(StringComparer.OrdinalIgnoreCase);

    internal readonly record struct DownloadSample(long Size, long Tick, long? LastChange = null)
    {
        internal DownloadSample Next(long size, long now) =>
            new(size, now, size == Size ? LastChange ?? Tick : now);

        internal bool IsStale => LastChange is long changed && Tick - changed >= 120_000;

        internal long BytesPerSecond(DownloadSample previous) =>
            Tick <= previous.Tick || Size <= previous.Size ? 0 : (long)((Size - previous.Size) / ((Tick - previous.Tick) / 1000d));
    }

    internal static string DownloadsFolder =>
        SHGetKnownFolderPath(new Guid("374de290-123f-4565-9164-39c4925e467b"), 0, IntPtr.Zero, out var path) == 0 && path is not null
            ? path : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");

    private void InitializeDownloads()
    {
        downloadTimer.Tick += (_, _) => SampleDownloads();
        Loaded += (_, _) => UpdateDownloadWatcher();
        Closed += (_, _) => StopDownloads();
    }

    private void StopDownloads()
    {
        var old = downloadWatcher;
        downloadWatcher = null;
        old?.Dispose();
        downloadTimer.Stop();
        downloads.Clear();
        observed = new(StringComparer.OrdinalIgnoreCase);
        if (!closing) ClearActivity("download");
    }

    private void UpdateDownloadWatcher()
    {
        bool wanted = preferences.BrowserDownloads && !IsDemo && Directory.Exists(DownloadsFolder);
        if (!wanted) { StopDownloads(); return; }
        if (downloadWatcher is not null) return;
        try
        {
            var watcher = downloadWatcher = new FileSystemWatcher(DownloadsFolder)
            {
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.Size
            };
            var pending = observed;
            void WatchPartial(object sender, FileSystemEventArgs e)
            {
                if (!IsPartial(e.FullPath) || !pending.TryAdd(e.FullPath, 0)) return;
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (downloadWatcher == watcher) Track(e.FullPath);
                }));
            }
            watcher.Created += WatchPartial;
            // Kiyan'dan önce açılmış veya yeniden devam eden indirmeyi ilk boyut değişiminde yakala.
            watcher.Changed += WatchPartial;
            watcher.Renamed += (_, e) => Dispatcher.BeginInvoke(new Action(() =>
            {
                if (downloadWatcher == watcher) Renamed(e.OldFullPath, e.FullPath);
            }));
            watcher.EnableRaisingEvents = true;
        }
        catch (Exception error) when (error is IOException or ArgumentException or UnauthorizedAccessException)
        {
            AppLog.Error("İndirilenler klasörü izlenemedi", error);
            StopDownloads();
        }
    }

    internal static bool IsPartial(string path) => PartialExtensions.Any(ext => path.EndsWith(ext, StringComparison.OrdinalIgnoreCase));

    private void Track(string path)
    {
        if (downloads.ContainsKey(path)) return;
        long size;
        try { size = new FileInfo(path).Length; }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { size = 0; }
        downloads[path] = new(size, Environment.TickCount64);
        downloadTimer.Start();
    }

    private void Renamed(string oldPath, string newPath)
    {
        observed.TryRemove(oldPath, out _);
        if (IsPartial(newPath))
        {
            observed.TryAdd(newPath, 0);
            if (downloads.Remove(oldPath, out var previous)) downloads[newPath] = previous;
            else Track(newPath);
            return;
        }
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
            if (!File.Exists(path))
            {
                downloads.Remove(path);
                observed.TryRemove(path, out _);
                continue;
            }
            long size;
            try { size = new FileInfo(path).Length; }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { continue; }
            var sample = downloads[path].Next(size, Environment.TickCount64);
            if (sample.IsStale)
            {
                downloads.Remove(path);
                observed.TryRemove(path, out _);
                continue;
            }
            totalSpeed += sample.BytesPerSecond(downloads[path]);
            totalSize += size;
            downloads[path] = sample;
        }
        if (downloads.Count == 0) { downloadTimer.Stop(); ClearActivity("download"); return; }
        string first = Path.GetFileNameWithoutExtension(downloads.Keys.First());
        SetActivity(new("download", Glyphs.Download, $"{totalSpeed / 1048576d:0.#} MB/s",
            Loc.T("İndiriliyor") + $" · {(first.Length > 22 ? first[..22] + "…" : first)}" + (downloads.Count > 1 ? $" +{downloads.Count - 1}" : "")
            + $" · {totalSize / 1048576d:0} MB · {totalSpeed / 1048576d:0.#} MB/s", 8));
    }
}
