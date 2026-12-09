using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace Kiyan;

/// <summary>
/// Ağ durumu: Wi-Fi/yerel gecikme için varsayılan ağ geçidine (modem), internet erişimi için seyrek olarak 1.1.1.1'e ICMP.
/// Başka veri gönderilmez.
/// </summary>
internal sealed class NetworkWatch
{
    private readonly Queue<long> gatewayHistory = new();
    private int internetFailures;
    private DateTime lastInternetCheck = DateTime.MinValue;
    internal bool InternetOk { get; private set; } = true;
    internal long? GatewayMs { get; private set; }
    internal string? Gateway { get; private set; }
    internal IReadOnlyCollection<long> History => gatewayHistory;

    internal static string? DefaultGateway() => NetworkInterface.GetAllNetworkInterfaces()
        .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
        .SelectMany(n => n.GetIPProperties().GatewayAddresses)
        .Select(g => g.Address)
        .FirstOrDefault(a => a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork && !a.Equals(System.Net.IPAddress.Any))?.ToString();

    internal async Task SampleAsync()
    {
        Gateway = DefaultGateway();
        using var ping = new Ping();
        if (Gateway is not null)
        {
            try
            {
                var reply = await ping.SendPingAsync(Gateway, 1200);
                GatewayMs = reply.Status == IPStatus.Success ? reply.RoundtripTime : null;
            }
            catch (PingException) { GatewayMs = null; }
            if (GatewayMs is { } ms)
            {
                gatewayHistory.Enqueue(ms);
                while (gatewayHistory.Count > 120) gatewayHistory.Dequeue();
            }
        }
        // İnternet erişimi 20 sn'de bir; kesinti sürerken 5 sn'de bir denenir.
        if (!InternetOk || DateTime.Now - lastInternetCheck > TimeSpan.FromSeconds(20))
        {
            lastInternetCheck = DateTime.Now;
            bool ok;
            try { ok = NetworkInterface.GetIsNetworkAvailable() && (await ping.SendPingAsync("1.1.1.1", 1500)).Status == IPStatus.Success; }
            catch (PingException) { ok = false; }
            internetFailures = ok ? 0 : internetFailures + 1;
            InternetOk = internetFailures < 2;
        }
    }

    /// <summary>Son üç ölçümün ortancası; tek seferlik sıçramalar uyarı vermez.</summary>
    internal long? RecentLatency
    {
        get
        {
            var recent = gatewayHistory.TakeLast(3).OrderBy(v => v).ToArray();
            return recent.Length < 3 ? null : recent[1];
        }
    }
}

/// <summary>NVIDIA anlık tekrar (Alt+F10, “.DVR.mp4”) ve kayıt (Alt+F9) dosyalarını video klasöründe izler.</summary>
internal sealed class NvidiaCaptureWatch : IDisposable
{
    private readonly FileSystemWatcher? watcher;
    internal event Action<string>? Created;

    internal static string? CaptureFolder()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\NVIDIA Corporation\Global\ShadowPlay\NVSPCAPS");
            if (key?.GetValue("DefaultPathW") is byte[] raw)
            {
                string path = System.Text.Encoding.Unicode.GetString(raw).TrimEnd('\0');
                if (Directory.Exists(path)) return path;
            }
        }
        catch (Exception error) when (error is UnauthorizedAccessException or System.Security.SecurityException or IOException) { }
        return null;
    }

    internal NvidiaCaptureWatch(string folder)
    {
        try
        {
            watcher = new FileSystemWatcher(folder, "*.mp4")
            { IncludeSubdirectories = true, NotifyFilter = NotifyFilters.FileName | NotifyFilters.Size, EnableRaisingEvents = true };
            watcher.Created += (_, e) => Created?.Invoke(e.FullPath);
            watcher.Renamed += (_, e) => { if (e.FullPath.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase)) Created?.Invoke(e.FullPath); };
        }
        catch (Exception error) when (error is IOException or ArgumentException or UnauthorizedAccessException) { watcher = null; }
    }

    internal bool Active => watcher is not null;

    internal static bool IsReplay(string path) => path.Contains(".DVR.", StringComparison.OrdinalIgnoreCase);
    internal static string GameOf(string path) => Path.GetFileName(Path.GetDirectoryName(path)) ?? "";

    public void Dispose() => watcher?.Dispose();
}

internal sealed record SteamJob(string AppId, string Name, long Done, long Total, bool Updating)
{
    internal int Percent => Total <= 0 ? 0 : (int)Math.Clamp(Done * 100 / Total, 0, 100);
}

/// <summary>Steam indirmelerini/güncellemelerini appmanifest dosyalarından okur (StateFlags, BytesDownloaded/BytesToDownload).</summary>
internal static class SteamWatch
{
    internal static IReadOnlyList<string> Libraries()
    {
        var roots = new List<string>();
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
            if (key?.GetValue("SteamPath") is string steam)
            {
                string vdf = Path.Combine(steam.Replace('/', '\\'), "steamapps", "libraryfolders.vdf");
                if (File.Exists(vdf))
                    foreach (Match match in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\""))
                        roots.Add(Path.Combine(match.Groups[1].Value.Replace(@"\\", @"\"), "steamapps"));
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Security.SecurityException) { }
        return roots.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    internal static IReadOnlyList<SteamJob> ActiveJobs(IEnumerable<string> libraries)
    {
        var jobs = new List<SteamJob>();
        foreach (var library in libraries)
        {
            IEnumerable<FileInfo> manifests;
            try { manifests = new DirectoryInfo(library).GetFiles("appmanifest_*.acf"); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { continue; }
            foreach (var file in manifests.Where(f => DateTime.Now - f.LastWriteTime < TimeSpan.FromHours(6)))
                if (Parse(file.FullName) is { } job) jobs.Add(job);
        }
        return jobs;
    }

    internal static SteamJob? Parse(string manifest)
    {
        string text;
        try { text = File.ReadAllText(manifest); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return null; }
        string Value(string key) => Regex.Match(text, $"\"{key}\"\\s+\"([^\"]*)\"").Groups[1].Value;
        long Number(string key) => long.TryParse(Value(key), out var n) ? n : 0;
        int flags = (int)Number("StateFlags");
        long toDownload = Number("BytesToDownload"), downloaded = Number("BytesDownloaded");
        long toStage = Number("BytesToStage"), staged = Number("BytesStaged");
        // 4 = tam kurulu; 1024 = güncelleme sürüyor; indirilecek bayt kaldıysa da sürüyor say.
        bool running = (flags & 1024) != 0 || (flags & 4) == 0 && toDownload > 0 || toDownload > 0 && downloaded < toDownload;
        if (!running) return null;
        long total = Math.Max(toDownload, toStage), done = toDownload > 0 ? downloaded : staged;
        return new(Value("appid"), Value("name"), done, total, (flags & 4) != 0);
    }
}
