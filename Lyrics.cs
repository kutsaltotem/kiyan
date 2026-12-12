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

internal readonly record struct LyricKey(string Artist, string Title, double Seconds)
{
    internal static LyricKey From(string artist, string title, double duration) =>
        new(artist, title, double.IsFinite(duration) && duration > 0 ? Math.Round(duration) : 0);
}

/// <summary>
/// Zaman damgalı şarkı sözleri. Yalnızca kullanıcı ayarlardan açtığında, çalan parçanın sanatçı/ad/süre bilgisiyle
/// herkese açık LRCLIB hizmetine sorgu gönderir. Hesap, anahtar veya kişisel veri kullanılmaz.
/// </summary>
internal sealed class Lyrics(HttpClient? client = null)
{
    private static readonly HttpClient Client = CreateClient();
    private readonly Dictionary<LyricKey, IReadOnlyList<LyricLine>> cache = new();
    private readonly Queue<LyricKey> order = new();
    private const int Capacity = 64;
    private static readonly Regex Stamp = new(@"\[(\d+):(\d+(?:\.\d+)?)\]", RegexOptions.Compiled);

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Kiyan/2.0 (+https://lrclib.net)");
        return client;
    }

    // null: geçici hata, boş liste: hizmette senkron söz yok.
    internal async Task<IReadOnlyList<LyricLine>?> FindAsync(LyricKey key, CancellationToken cancel)
    {
        cancel.ThrowIfCancellationRequested();
        if (cache.TryGetValue(key, out var cached)) return cached;
        IReadOnlyList<LyricLine> lines = [];
        try
        {
            string url = "https://lrclib.net/api/get?artist_name=" + Uri.EscapeDataString(key.Artist) +
                "&track_name=" + Uri.EscapeDataString(key.Title) +
                (key.Seconds > 0 ? "&duration=" + key.Seconds.ToString(CultureInfo.InvariantCulture) : "");
            using var response = await (client ?? Client).GetAsync(url, cancel);
            if (response.IsSuccessStatusCode)
            {
                using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancel));
                if (json.RootElement.TryGetProperty("syncedLyrics", out var synced) && synced.ValueKind == JsonValueKind.String)
                    lines = Parse(synced.GetString() ?? "");
            }
            else if (response.StatusCode != System.Net.HttpStatusCode.NotFound) return null;
        }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException or JsonException or InvalidOperationException)
        {
            cancel.ThrowIfCancellationRequested();
            return null;
        }
        cancel.ThrowIfCancellationRequested();
        if (cache.TryAdd(key, lines))
        {
            order.Enqueue(key);
            if (order.Count > Capacity) cache.Remove(order.Dequeue());
        }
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

    // Parse zaman sırasını sağlar. Eşit damgalarda son satır geçerli kalır.
    private static int FirstUpcoming(IReadOnlyList<LyricLine> lines, double seconds)
    {
        int low = 0, high = lines.Count;
        double boundary = seconds + .15;
        while (low < high)
        {
            int middle = low + (high - low) / 2;
            if (lines[middle].Seconds > boundary) high = middle;
            else low = middle + 1;
        }
        return low;
    }

    internal static string? Next(IReadOnlyList<LyricLine> lines, double seconds)
    {
        for (int i = FirstUpcoming(lines, seconds); i < lines.Count; i++)
        {
            string text = lines[i].Text;
            if (!string.IsNullOrWhiteSpace(text)) return text;
        }
        return null;
    }

    internal static int IndexAt(IReadOnlyList<LyricLine> lines, double seconds) => FirstUpcoming(lines, seconds) - 1;

    internal static string? At(IReadOnlyList<LyricLine> lines, double seconds)
    {
        int index = IndexAt(lines, seconds);
        return index >= 0 ? lines[index].Text : null;
    }
}
