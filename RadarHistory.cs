using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Kiyan;

internal sealed record RadarHit(string Artist, string Title, DateTimeOffset When)
{
    public string Label => Artist.Length == 0 ? Title : $"{Artist} – {Title}";
}

/// <summary>Müzik Radarı'nın tanıdığı son 30 şarkı; yalnız bu bilgisayarda (%LOCALAPPDATA%\Kiyan\radar-gecmisi.json).</summary>
internal static class RadarHistory
{
    private const int Keep = 30;
    internal static string FilePath { get; set; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Kiyan", "radar-gecmisi.json");

    internal static IReadOnlyList<RadarHit> Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return [];
            var hits = JsonSerializer.Deserialize<List<RadarHit>>(File.ReadAllText(FilePath));
            return hits?.Where(hit => hit is not null && !string.IsNullOrWhiteSpace(hit.Title))
                .Select(hit => hit with { Artist = hit.Artist?.Trim() ?? "", Title = hit.Title.Trim() })
                .Take(Keep).ToList() ?? [];
        }
        catch (Exception error) when (error is IOException or JsonException or UnauthorizedAccessException) { return []; }
    }

    internal static void Add(string artist, string title)
    {
        if (string.IsNullOrWhiteSpace(title)) return;
        artist = artist.Trim();
        title = title.Trim();
        var list = Load().Where(hit => !(hit.Artist == artist && hit.Title == title)).ToList();
        list.Insert(0, new(artist, title, DateTimeOffset.Now));
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(list.Take(Keep).ToList()));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
    }

    internal static void Clear()
    {
        try { if (File.Exists(FilePath)) File.Delete(FilePath); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
    }
}
