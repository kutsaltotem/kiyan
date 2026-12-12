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
    private long? lastInternetCheck;
    private int generation;
    internal bool InternetOk { get; private set; } = true;
    internal long? GatewayMs { get; private set; }
    internal string? Gateway { get; private set; }
    internal IReadOnlyCollection<long> History => gatewayHistory;

    internal static string? DefaultGateway() => NetworkInterface.GetAllNetworkInterfaces()
        .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
        .SelectMany(n => n.GetIPProperties().GatewayAddresses)
        .Select(g => g.Address)
        .FirstOrDefault(a => a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork && !a.Equals(System.Net.IPAddress.Any))?.ToString();

    internal void Reset()
    {
        generation++;
        gatewayHistory.Clear();
        Gateway = null;
        GatewayMs = null;
        lastInternetCheck = null;
        internetFailures = 0;
        InternetOk = true;
    }

    internal void RecordGateway(string? gateway, long? latency)
    {
        if (gateway != Gateway)
        {
            gatewayHistory.Clear();
            lastInternetCheck = null;
            internetFailures = 0;
        }
        Gateway = gateway;
        GatewayMs = gateway is null ? null : latency;
        if (GatewayMs is not { } ms)
        {
            gatewayHistory.Clear();
            return;
        }
        gatewayHistory.Enqueue(ms);
        while (gatewayHistory.Count > 120) gatewayHistory.Dequeue();
    }

    internal async Task<bool> SampleAsync()
    {
        int sample = generation;
        var gateway = DefaultGateway();
        using var ping = new Ping();
        long? latency = null;
        if (gateway is not null)
        {
            try
            {
                var reply = await ping.SendPingAsync(gateway, 1200);
                if (reply.Status == IPStatus.Success) latency = reply.RoundtripTime;
            }
            catch (PingException) { }
        }
        if (sample != generation) return false;
        RecordGateway(gateway, latency);
        // İnternet erişimi 20 sn'de bir; kesinti sürerken 5 sn'de bir denenir.
        long now = Environment.TickCount64;
        if (!InternetOk || lastInternetCheck is null || now - lastInternetCheck >= 20000)
        {
            bool ok;
            try { ok = NetworkInterface.GetIsNetworkAvailable() && (await ping.SendPingAsync("1.1.1.1", 1500)).Status == IPStatus.Success; }
            catch (PingException) { ok = false; }
            if (sample != generation) return false;
            lastInternetCheck = now;
            internetFailures = ok ? 0 : internetFailures + 1;
            InternetOk = internetFailures < 2;
        }
        return true;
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

internal enum NvidiaEvent { ReplayOn, ReplayOff, ReplaySaved, RecordStart, RecordStop, ProtectedContent, Interrupted }

/// <summary>
/// NVIDIA'nın kendi günlüğünü (CaptureCore.log) kuyruktan okur: anlık tekrar açıldı/kapandı (Alt+Shift+F10),
/// kayıt başladı/bitti (Alt+F9), anlık tekrar kaydedildi. Yalnız okunur; dosya NVIDIA'nındır.
/// </summary>
internal sealed class NvidiaLogWatch
{
    internal static string LogPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
        "NVIDIA Corporation", "ShadowPlay", "CaptureCore.log");
    private long offset = -1;
    private string? manualSession;
    private bool protectedContent;
    private string partialLine = "";

    internal void Reset()
    {
        offset = -1;
        manualSession = null;
        protectedContent = false;
        partialLine = "";
        Recording = ReplayActive = false;
    }
    internal bool ReplayActive { get; private set; }
    internal bool Recording { get; private set; }

    /// <summary>Günlükteki yeni satırları okuyup olayları döndürür. İlk çağrıda yalnız son durumu öğrenir.</summary>
    internal IReadOnlyList<NvidiaEvent> Poll(string? path = null)
    {
        var events = new List<NvidiaEvent>();
        try
        {
            path ??= LogPath;
            if (!File.Exists(path)) { Reset(); return events; }
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (stream.Length < offset) Reset();
            bool first = offset < 0;
            if (first) offset = Math.Max(0, stream.Length - 262144);
            if (stream.Length == offset) return events;
            stream.Seek(offset, SeekOrigin.Begin);
            using var reader = new StreamReader(stream);
            string text = partialLine + reader.ReadToEnd();
            offset = stream.Position;
            // Bir komut iki yoklama arasına bölünebilir. Yalnız tamamlanan satırları işle.
            int end = text.LastIndexOf('\n') + 1;
            partialLine = text[Math.Max(end, text.Length - 4096)..];
            foreach (var line in text[..end].Split('\n'))
            {
                if (Recording && line.Contains("NVFBC_ERROR_PROTECTED_CONTENT", StringComparison.Ordinal))
                    protectedContent = true;
                NvidiaEvent? found = Parse(line);
                // Hata ile kapanan oturum STOP_MANUAL göndermeyebilir.
                if (Recording && manualSession != null &&
                    line.Contains("CServerImpl::DestroyCaptureSession: IN ", StringComparison.Ordinal) &&
                    Session(line) == manualSession)
                {
                    if (!first) events.Add(protectedContent ? NvidiaEvent.ProtectedContent : NvidiaEvent.Interrupted);
                    found = NvidiaEvent.RecordStop;
                }
                if (found is not { } e) continue;
                if (e is NvidiaEvent.RecordStart or NvidiaEvent.RecordStop) protectedContent = false;
                if (e == NvidiaEvent.RecordStart) manualSession = Session(line);
                if (e == NvidiaEvent.RecordStop) manualSession = null;
                ReplayActive = e switch { NvidiaEvent.ReplayOn => true, NvidiaEvent.ReplayOff => false, _ => ReplayActive };
                Recording = e switch { NvidiaEvent.RecordStart => true, NvidiaEvent.RecordStop => false, _ => Recording };
                if (!first) events.Add(e);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        return events;
    }

    private static string? Session(string line)
    {
        int start = line.IndexOf("hSession(", StringComparison.Ordinal);
        if (start < 0) return null;
        int end = line.IndexOf(')', start);
        return end > start + 9 ? line[(start + 9)..end] : null;
    }

    internal static NvidiaEvent? Parse(string line)
    {
        if (line.Contains("DVR Active = true", StringComparison.Ordinal)) return NvidiaEvent.ReplayOn;
        if (line.Contains("DVR Active = false", StringComparison.Ordinal)) return NvidiaEvent.ReplayOff;
        int cmd = line.IndexOf("cmd: (", StringComparison.Ordinal);
        if (cmd < 0) return null;
        string command = line[(cmd + 6)..].Split(')')[0];
        return command switch
        {
            "START_MANUAL" => NvidiaEvent.RecordStart,
            "STOP_AND_SAVE_MANUAL" or "STOP_MANUAL" or "CANCEL_MANUAL" => NvidiaEvent.RecordStop,
            "IR_SAVE" => NvidiaEvent.ReplaySaved,
            _ when command.Contains("DVR", StringComparison.Ordinal) && command.Contains("SAVE", StringComparison.Ordinal) => NvidiaEvent.ReplaySaved,
            _ => null
        };
    }

    /// <summary>NVIDIA ayarlarındaki kısayol (ör. DVRHKey → “Ctrl+Alt+F10”); kayıt defterinden okunur.</summary>
    internal static string? Hotkey(string name)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\NVIDIA Corporation\Global\ShadowPlay\NVSPCAPS");
            if (key?.GetValue(name + "Count") is not byte[] countRaw || countRaw.Length < 1) return null;
            var parts = new List<string>();
            for (int i = 0; i < countRaw[0]; i++)
                if (key.GetValue(name + i) is byte[] raw && raw.Length > 0)
                    parts.Add(raw[0] switch
                    {
                        0x10 => "Shift", 0x11 => "Ctrl", 0x12 => "Alt", >= 0x70 and <= 0x87 => "F" + (raw[0] - 0x6F),
                        >= 0x30 and <= 0x5A => ((char)raw[0]).ToString(), _ => $"0x{raw[0]:X2}"
                    });
            return parts.Count == 0 ? null : string.Join("+", parts);
        }
        catch (Exception error) when (error is UnauthorizedAccessException or System.Security.SecurityException or IOException) { return null; }
    }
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

    internal static (Dictionary<string, SteamJob> Active, HashSet<string> Installed) Scan(IEnumerable<string> libraries)
    {
        var latest = new Dictionary<string, FileInfo>(StringComparer.OrdinalIgnoreCase);
        var cutoff = DateTime.UtcNow.AddHours(-6);
        foreach (var library in libraries)
        {
            try
            {
                foreach (var file in new DirectoryInfo(library).GetFiles("appmanifest_*.acf"))
                {
                    if (file.LastWriteTimeUtc < cutoff) continue;
                    if (!latest.TryGetValue(file.Name, out var old) || file.LastWriteTimeUtc > old.LastWriteTimeUtc)
                        latest[file.Name] = file;
                }
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        }

        var active = new Dictionary<string, SteamJob>();
        var installed = new HashSet<string>();
        foreach (var file in latest.Values)
        {
            var job = Parse(file.FullName, out string? installedId);
            if (job is not null) active[job.AppId] = job;
            if (installedId is not null) installed.Add(installedId);
        }
        return (active, installed);
    }

    internal static SteamJob? Parse(string manifest) => Parse(manifest, out _);

    private static SteamJob? Parse(string manifest, out string? installedId)
    {
        installedId = null;
        string text;
        try { text = File.ReadAllText(manifest); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return null; }
        string Value(string key) => Regex.Match(text, $"\"{key}\"\\s+\"([^\"]*)\"").Groups[1].Value;
        long Number(string key) => long.TryParse(Value(key), out var n) ? n : 0;
        int flags = (int)Number("StateFlags");
        long toDownload = Number("BytesToDownload"), downloaded = Number("BytesDownloaded");
        long toStage = Number("BytesToStage"), staged = Number("BytesStaged");
        string appId = Value("appid");
        if (!uint.TryParse(appId, out uint id) || id == 0
            || !string.Equals(Path.GetFileName(manifest), $"appmanifest_{id}.acf", StringComparison.OrdinalIgnoreCase)) return null;
        // Yalnız FullyInstalled. Duraklatma, iptal veya okunamayan dosya bitiş kanıtı değildir.
        if (flags == 4) installedId = appId;
        if (!IsRunning(flags)) return null;
        // İndirme bitmediyse ilerleme indirilen bayttır (Steam arayüzü de bunu gösterir); sonra diske yazma (staging).
        bool downloading = toDownload > 0 && downloaded < toDownload;
        long total = downloading ? toDownload : toStage > 0 ? toStage : toDownload;
        long done = downloading ? downloaded : toStage > 0 ? staged : downloaded;
        return new(appId, Value("name"), done, total, (flags & 4) != 0);
    }

    /// <summary>
    /// Steam StateFlags: güncelleme gerçekten çalışıyor mu? 256 UpdateRunning, 1024 UpdateStarted, 262144 AddingFiles,
    /// 524288 Preallocating, 1048576 Downloading, 2097152 Staging, 4194304 Committing. 2 (UpdateRequired) ya da 512 (duraklatıldı)
    /// tek başına çalışıyor sayılmaz; yoksa bekleyen güncelleme sonsuza dek %0 görünür.
    /// </summary>
    internal static bool IsRunning(int flags) =>
        (flags & 512) == 0 && (flags & (256 | 1024 | 262144 | 524288 | 1048576 | 2097152 | 4194304)) != 0;
}

/// <summary>
/// Steam ilerlemeyi appmanifest'e yalnız indirme durunca yazar; indirme sürerken dosyadaki sayı donar. Canlı ilerleme için:
/// Steam günlüğü (logs\content_log.txt) "App update changed : …Downloading" satırını anında yazar; o sürede ağ kartlarına
/// gelen baytlar Steam'in son yazdığı değerin üstüne eklenir. Steam yeni değer yazınca tahmin sıfırlanır. Tahmin, Steam
/// doğrulayana kadar indirmenin %99'unu geçmez. Diskteki klasör boyutu kullanılmaz: Steam dosyaları baştan tam boyutta ayırır.
/// </summary>
internal static class SteamLive
{
    private static readonly Dictionary<string, (long Recorded, long Extra)> estimates = new();
    private static readonly HashSet<string> downloading = new();
    private static readonly Regex Change = new(@"AppID (\d+) App update changed : (.*)$", RegexOptions.Compiled);
    private static long logPosition = -1, lastReceived = -1;

    internal static SteamJob Adjust(SteamJob job)
    {
        Tick();
        bool inDownload = job.Total > 0 && job.Done < job.Total && downloading.Contains(job.AppId);
        if (!estimates.TryGetValue(job.AppId, out var e) || e.Recorded != job.Done) e = (job.Done, 0);
        estimates[job.AppId] = e;
        if (!inDownload || e.Extra <= 0) return job;
        long estimate = Math.Min(job.Done + e.Extra, job.Total * 99 / 100);
        return job with { Done = Math.Max(job.Done, estimate) };
    }

    private static DateTime lastTick;

    /// <summary>Günlükteki yeni satırları okur, indirme süren uygulamalara son ölçümden beri gelen baytları ekler.</summary>
    private static void Tick()
    {
        if (DateTime.UtcNow - lastTick < TimeSpan.FromSeconds(1)) return; // aynı örneklemede birden çok iş
        lastTick = DateTime.UtcNow;
        ReadLog();
        long received = Received();
        if (lastReceived >= 0 && received >= lastReceived && downloading.Count > 0)
        {
            long share = (received - lastReceived) / downloading.Count;
            foreach (var id in downloading)
                if (estimates.TryGetValue(id, out var e)) estimates[id] = (e.Recorded, e.Extra + share);
        }
        lastReceived = received;
    }

    private static void ReadLog()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
            if (key?.GetValue("SteamPath") is not string steam) return;
            string log = Path.Combine(steam.Replace('/', '\\'), "logs", "content_log.txt");
            using var stream = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (logPosition < 0 || logPosition > stream.Length) logPosition = Math.Max(0, stream.Length - 64 * 1024);
            stream.Seek(logPosition, SeekOrigin.Begin);
            using var reader = new StreamReader(stream);
            string? line;
            while ((line = reader.ReadLine()) is not null)
            {
                var match = Change.Match(line);
                if (!match.Success) continue;
                if (match.Groups[2].Value.Contains("Downloading", StringComparison.Ordinal)
                    && !match.Groups[2].Value.Contains("Stopping", StringComparison.Ordinal)) downloading.Add(match.Groups[1].Value);
                else downloading.Remove(match.Groups[1].Value);
            }
            logPosition = stream.Length;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Security.SecurityException) { }
    }

    private static long Received()
    {
        long sum = 0;
        try
        {
            foreach (var nic in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
                if (nic.OperationalStatus == System.Net.NetworkInformation.OperationalStatus.Up
                    && nic.NetworkInterfaceType is not System.Net.NetworkInformation.NetworkInterfaceType.Loopback
                    and not System.Net.NetworkInformation.NetworkInterfaceType.Tunnel)
                    sum += nic.GetIPStatistics().BytesReceived;
        }
        catch (System.Net.NetworkInformation.NetworkInformationException) { }
        return sum;
    }
}
