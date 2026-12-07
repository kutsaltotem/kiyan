using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Kiyan;

internal enum ClipKind { Text, Link, Code, Color, Image }

internal sealed record ClipEntry(ClipKind Kind, string? Text, byte[]? Png)
{
    internal const int MaxText = 24_000, MaxImage = 1_500_000;
    internal int Size => Png?.Length ?? (Text?.Length ?? 0) * 2;
    internal bool Valid => Kind == ClipKind.Image
        ? Text is null && Png is { Length: > 0 and <= MaxImage }
        : Enum.IsDefined(Kind) && Png is null && Text is { Length: > 0 and <= MaxText };
    [JsonIgnore] public string Preview => Text?.Trim().Split('\n', 2)[0].TrimEnd() ?? "Pano görseli";
    [JsonIgnore]
    public BitmapSource? Thumbnail
    {
        get
        {
            try { return ReadImage(); }
            catch (Exception error) when (error is FileFormatException or NotSupportedException) { return null; }
        }
    }

    internal static ClipEntry? FromText(string? text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > MaxText) return null;
        string value = text.Trim();
        ClipKind kind = ClipKind.Text;
        if (Regex.IsMatch(value, @"\A#(?:[0-9a-f]{3}|[0-9a-f]{4}|[0-9a-f]{6}|[0-9a-f]{8})\z", RegexOptions.IgnoreCase))
            kind = ClipKind.Color;
        else if (!value.Any(char.IsWhiteSpace) && Uri.TryCreate(value, UriKind.Absolute, out var uri)
            && uri.Scheme is "https" or "http")
            kind = ClipKind.Link;
        else if (value.StartsWith("```", StringComparison.Ordinal) || Regex.IsMatch(value,
            @"\A(?:using\s+\w|import\s+\w|def\s+\w+\(|(?:const|let|var)\s+\w+\s*=|(?:git|dotnet)\s+\w+)"))
            kind = ClipKind.Code;
        return new(kind, text, null);
    }

    internal static ClipEntry? FromImage(BitmapSource image)
    {
        double scale = 1024.0 / Math.Max(image.PixelWidth, image.PixelHeight);
        var png = new PngBitmapEncoder();
        var source = scale < 1 ? new TransformedBitmap(image, new ScaleTransform(scale, scale)) : image;
        png.Frames.Add(BitmapFrame.Create(source));
        using var stream = new MemoryStream();
        png.Save(stream);
        return stream.Length is > 0 and <= MaxImage ? new(ClipKind.Image, null, stream.ToArray()) : null;
    }

    internal BitmapSource? ReadImage()
    {
        if (Png is null) return null;
        using var stream = new MemoryStream(Png, writable: false);
        return BitmapFrame.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
    }

    internal bool Matches(ClipEntry other) => Kind == other.Kind && Text == other.Text &&
        (Png is null ? other.Png is null : other.Png is not null && Png.AsSpan().SequenceEqual(other.Png));
}

internal sealed class ClipboardShelf(string? path)
{
    private const int MaxItems = 20, MaxBytes = 6_000_000, MaxFile = 20_000_000;
    private List<ClipEntry> entries = [];
    internal IReadOnlyList<ClipEntry> Entries => entries;
    internal static string LocalPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Kiyan", "pano.dat");

    internal void Reload()
    {
        if (path is not null) entries = ReadFile();
    }

    internal void Add(ClipEntry item)
    {
        if (!item.Valid) return;
        Change(list =>
        {
            list.RemoveAll(item.Matches);
            list.Insert(0, item);
            while (list.Count > MaxItems || list.Sum(entry => entry.Size) > MaxBytes)
                list.RemoveAt(list.Count - 1);
        });
    }

    internal void Remove(ClipEntry item) => Change(list => list.RemoveAll(item.Matches));
    internal void Clear() => Change(list => list.Clear(), discardExisting: true);

    private List<ClipEntry> ReadFile()
    {
        var info = new FileInfo(path!);
        if (!info.Exists) return [];
        if (info.Length > MaxFile) throw new InvalidDataException("Pano rafı dosyası sınırı aşıyor.");
        byte[] plain = ProtectedData.Unprotect(File.ReadAllBytes(path!), null, DataProtectionScope.CurrentUser);
        try
        {
            var saved = JsonSerializer.Deserialize<List<ClipEntry>>(plain);
            return saved?.Where(entry => entry is { Valid: true }).Take(MaxItems).ToList() ?? [];
        }
        finally { CryptographicOperations.ZeroMemory(plain); }
    }

    private void Change(Action<List<ClipEntry>> edit, bool discardExisting = false)
    {
        if (path is null) { edit(entries); return; }
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var guard = new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        List<ClipEntry> updated = discardExisting ? [] : ReadFile();
        edit(updated);
        if (updated.Count == 0)
        {
            File.Delete(path);
            entries = updated;
            return;
        }

        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        byte[] plain = JsonSerializer.SerializeToUtf8Bytes(updated);
        try
        {
            byte[] encrypted = ProtectedData.Protect(plain, null, DataProtectionScope.CurrentUser);
            File.WriteAllBytes(temporary, encrypted);
            File.Move(temporary, path, overwrite: true);
            entries = updated;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plain);
            File.Delete(temporary);
        }
    }
}
