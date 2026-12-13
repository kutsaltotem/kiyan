using System;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;

namespace Kiyan;

/// <summary>
/// YASB üst şeridinden “paneli aç” isteği. YASB (FrameDashboard.qml) istek dosyasına “kimlik|zaman” yazar; Kiyan paneli
/// gerçekten açtıysa (ya da zaten açıksa) aynı kimliği yanıt dosyasına yazar. Kiyan kapalı, F10 ile gizli, tam ekran
/// uygulamanın arkasında ya da meşgulse yanıt yazılmaz ve YASB kendi dashboard'unu açar.
/// Klasör AppData dışında: paketli uygulamalardan başlatılan süreçlerde AppData yazmaları yönlendiriliyor.
/// </summary>
internal sealed class BarBridge : IDisposable
{
    internal const string RequestName = "panel-istek.txt", AnswerName = "panel-yanit.txt";
    /// <summary>Bundan eski istek yok sayılır: YASB o ana kadar kendi dashboard'una dönmüş olabilir, ikisi birden açılmasın.</summary>
    internal const long MaxAge = 300;

    private readonly string folder;
    private readonly Func<string, Task<bool>> open;
    private readonly FileSystemWatcher watcher;
    private readonly object gate = new();
    private string lastId = "";

    internal static string DefaultFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config", "kiyan");

    /// <param name="open">Panel açıldıysa true. Kimliği, kendi iş parçacığında isteğin hâlâ taze olduğunu denetlemek için alır.</param>
    internal BarBridge(string folder, Func<string, Task<bool>> open)
    {
        this.folder = folder;
        this.open = open;
        Directory.CreateDirectory(folder);
        watcher = new FileSystemWatcher(folder, RequestName)
        {
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size
        };
        watcher.Created += Requested;
        watcher.Changed += Requested;
        watcher.Renamed += Requested;
        watcher.EnableRaisingEvents = true;
    }

    internal static long Now => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

    /// <summary>İsteğin geldiği şeritte bir nokta (“kimlik|zaman|x,y”); yoksa null (birincil ekran).</summary>
    internal static System.Drawing.Point? Origin(string text)
    {
        var parts = text.Trim().Split('|');
        if (parts.Length != 3) return null;
        var place = parts[2].Split(',');
        return place.Length == 2 && int.TryParse(place[0], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int x)
            && int.TryParse(place[1], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int y) ? new(x, y) : null;
    }

    /// <summary>“kimlik|unix-ms” ya da “kimlik|unix-ms|x,y”: kimlik kısa harf/rakam, zaman taze olmalı.</summary>
    internal static string? FreshId(string text, long now)
    {
        var parts = text.Trim().Split('|');
        if (parts.Length is not (2 or 3) || parts[0].Length is 0 or > 40) return null;
        if (parts.Length == 3 && Origin(text) is null) return null;
        foreach (char letter in parts[0]) if (!char.IsAsciiLetterOrDigit(letter)) return null;
        if (!long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out long sent)) return null;
        return now - sent is >= -50 and <= MaxAge ? parts[0] : null;
    }

    private async void Requested(object sender, FileSystemEventArgs e)
    {
        try
        {
            string path = Path.Combine(folder, RequestName);
            string? text = null;
            for (int attempt = 0; attempt < 5 && string.IsNullOrWhiteSpace(text); attempt++)
            {
                if (attempt > 0) await Task.Delay(10).ConfigureAwait(false);
                try
                {
                    using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                    if (stream.Length > 200) return;
                    using var reader = new StreamReader(stream);
                    text = reader.ReadToEnd();
                }
                catch (IOException) { }
            }
            if (text is null || FreshId(text, Now) is not { } id) return;
            // Tek yazma birden çok dosya olayı üretir; her istek bir kez işlenir.
            lock (gate)
            {
                if (id == lastId) return;
                lastId = id;
            }
            if (await open(text).ConfigureAwait(false)) File.WriteAllText(Path.Combine(folder, AnswerName), id);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or TaskCanceledException)
        {
            AppLog.Error("YASB panel isteği işlenemedi", error);
        }
    }

    public void Dispose() => watcher.Dispose();
}
