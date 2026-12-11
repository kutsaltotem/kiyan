using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Kiyan;

internal readonly record struct LyricLine(double Seconds, string Text);

/// <summary>
/// Zaman damgalı şarkı sözleri. Yalnızca kullanıcı ayarlardan açtığında, çalan parçanın sanatçı/ad/süre bilgisiyle
/// herkese açık LRCLIB hizmetine sorgu gönderir. Hesap, anahtar veya kişisel veri kullanılmaz.
/// </summary>
internal static class Lyrics
{
    private static readonly HttpClient Client = CreateClient();
    private static readonly Dictionary<string, IReadOnlyList<LyricLine>> Cache = new();
    private static readonly Regex Stamp = new(@"\[(\d+):(\d+(?:\.\d+)?)\]", RegexOptions.Compiled);

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Kiyan/2.0 (+https://lrclib.net)");
        return client;
    }

    internal static async Task<IReadOnlyList<LyricLine>> FindAsync(string artist, string title, double duration, CancellationToken cancel)
    {
        string key = $"{artist}\n{title}";
        if (Cache.TryGetValue(key, out var cached)) return cached;
        IReadOnlyList<LyricLine> lines = [];
        try
        {
            string url = "https://lrclib.net/api/get?artist_name=" + Uri.EscapeDataString(artist) +
                "&track_name=" + Uri.EscapeDataString(title) +
                (duration > 0 ? "&duration=" + Math.Round(duration).ToString(CultureInfo.InvariantCulture) : "");
            using var response = await Client.GetAsync(url, cancel);
            if (response.IsSuccessStatusCode)
            {
                using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancel));
                if (json.RootElement.TryGetProperty("syncedLyrics", out var synced) && synced.ValueKind == JsonValueKind.String)
                    lines = Parse(synced.GetString() ?? "");
            }
        }
        catch (Exception error) when (error is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException)
        {
            if (cancel.IsCancellationRequested) throw new OperationCanceledException(cancel);
            return [];
        }
        Cache[key] = lines;
        return lines;
    }

    internal static IReadOnlyList<LyricLine> Parse(string lrc)
    {
        var lines = new List<LyricLine>();
        foreach (string raw in lrc.Split('\n'))
        {
            var matches = Stamp.Matches(raw);
            if (matches.Count == 0) continue;
            string text = Stamp.Replace(raw, "").Trim();
            foreach (Match match in matches)
            {
                if (!int.TryParse(match.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int minutes)
                    || !double.TryParse(match.Groups[2].Value, NumberStyles.AllowDecimalPoint,
                        CultureInfo.InvariantCulture, out double part) || !double.IsFinite(part) || part >= 60) continue;
                double seconds = minutes * 60d + part;
                lines.Add(new(seconds, text.Length == 0 ? "♪" : text));
            }
        }
        lines.Sort((a, b) => a.Seconds.CompareTo(b.Seconds));
        return lines;
    }

    /// <summary>Şu anki satırdan sonra gelen ilk boş olmayan satır.</summary>
    internal static string? Next(IReadOnlyList<LyricLine> lines, double seconds)
    {
        foreach (var line in lines)
            if (line.Seconds > seconds + .15 && line.Text.Trim().Length > 0) return line.Text;
        return null;
    }
    internal static int IndexAt(IReadOnlyList<LyricLine> lines, double seconds)
    {
        int i = 0;
        while (i < lines.Count && lines[i].Seconds <= seconds + .15) i++;
        return i - 1;
    }

    internal static string? At(IReadOnlyList<LyricLine> lines, double seconds)
    {
        int i = IndexAt(lines, seconds);
        return i >= 0 ? lines[i].Text : null;
    }
}
