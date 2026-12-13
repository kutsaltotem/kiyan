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

internal enum ClipKind { Text, Link, Code, Color, Image, File }

internal sealed record ClipEntry(ClipKind Kind, string? Text, byte[]? Png)
{
    internal const int MaxText = 24_000, MaxImage = 1_500_000;
    internal int Size => Png?.Length ?? (Text?.Length ?? 0) * 2;
    public DateTimeOffset? Added { get; init; }
    public bool Pinned { get; init; }
    [JsonIgnore] public string MetaLabel
    {
        get
        {
            string age = Added is not { } added ? "" : (DateTimeOffset.Now - added) switch
            {
                var span when span.TotalMinutes < 1 => " · " + Loc.T("şimdi"),
                var span when span.TotalHours < 1 => $" · {(int)span.TotalMinutes} " + Loc.T("dk önce"),
                var span when span.TotalDays < 1 => $" · {(int)span.TotalHours} " + Loc.T("sa önce"),
                var span => $" · {(int)span.TotalDays} " + Loc.T("gün önce")
            };
            return (Pinned ? "📌 " : "") + KindLabel + age;
        }
    }
    internal bool Valid => Kind == ClipKind.Image
        ? Text is null && Png is { Length: > 0 and <= MaxImage }
        : Enum.IsDefined(Kind) && Png is null && Text is { Length: > 0 and <= MaxText };
    [JsonIgnore] public string KindLabel => Loc.T(Kind switch
    {
        ClipKind.Link => "BAĞLANTI",
        ClipKind.Code => "KOD",
        ClipKind.Color => "RENK",
        ClipKind.Image => "GÖRSEL",
        ClipKind.File => "DOSYA",
        _ => "METİN"
    });
    [JsonIgnore] public string Preview => Kind == ClipKind.File && Text is { } file ? System.IO.Path.GetFileName(file.TrimEnd('\\'))
        : Text?.Trim().Split('\n', 2)[0].TrimEnd() ?? Loc.T("Pano görseli");

    // Dosya içeriğine veya klasör yoluna bakmadan yalnız görünen adı ara.
    internal bool MatchesSearch(string query)
    {
        if (query.Length == 0) return true;
        string value = Kind == ClipKind.File ? Preview : Text ?? Preview;
        return value.Contains(query, StringComparison.CurrentCultureIgnoreCase)
            || (Kind == ClipKind.Image && "Pano görseli".Contains(query, StringComparison.CurrentCultureIgnoreCase));
    }

    /// <summary>Dosya Tepsisi kaydı: dosya kopyalanmaz, yalnız yolu tutulur.</summary>
    internal static ClipEntry? FromFile(string path) =>
        (System.IO.File.Exists(path) || System.IO.Directory.Exists(path)) && path.Length <= MaxText ? new(ClipKind.File, path, null) : null;
    /// <summary>Geniş raftaki kart için birkaç satırlık metin; görselde boş.</summary>
    [JsonIgnore] public string Body => Kind == ClipKind.Color && ColorText is { } converted ? Text!.Trim() + "\n" + converted
        : Kind == ClipKind.File ? Preview : Text is null ? "" : (Text.Length > 320 ? Text[..320] + "…" : Text).Trim();

    /// <summary>Dosya kartında adın altındaki klasör adı; diğerlerinde boş.</summary>
    [JsonIgnore] public string Folder => Kind == ClipKind.File && System.IO.Path.GetDirectoryName(Text!.TrimEnd('\\')) is { Length: > 0 } parent
        ? System.IO.Path.GetFileName(parent) is { Length: > 0 } name ? name : parent : "";

    /// <summary>İpucu: kartta yalnız adı görünen dosyanın tam yolu.</summary>
    [JsonIgnore] public string Hint => Kind == ClipKind.File ? Text! : Preview;

    /// <summary>Dosyanın Gezgin önizlemesi ya da büyük simgesi; arka planda yüklenir (Binding IsAsync).</summary>
    [JsonIgnore] public BitmapSource? FilePreview => Kind == ClipKind.File ? ShellPreview.For(Text!) : null;

    /// <summary>Renk kaydı için RGB ve HSL karşılığı (ör. “rgb(149, 225, 200) · hsl(161, 59%, 73%)”).</summary>
    [JsonIgnore] public string? ColorText => ParseColor() is { } c ? $"rgb({c.R}, {c.G}, {c.B}) · {Hsl(c)}" : null;

    [JsonIgnore]
    public BitmapSource? Thumbnail
    {
        get
        {
            try
            {
                return Kind == ClipKind.Color && ParseColor() is { } color ? Swatch(color)
                    : Kind == ClipKind.File && Text is { } file ? AppIcons.For(file) as BitmapSource ?? ShellPreview.For(file) : ReadImage();
            }
            catch (Exception error) when (error is FileFormatException or NotSupportedException) { return null; }
        }
    }

    private Color? ParseColor()
    {
        if (Kind != ClipKind.Color || Text is null) return null;
        try { return (Color)ColorConverter.ConvertFromString(Text.Trim()); }
        catch (FormatException) { return null; }
    }

    private static BitmapSource Swatch(Color color)
    {
        var pixels = new byte[16 * 16 * 4];
        for (int i = 0; i < pixels.Length; i += 4) { pixels[i] = color.B; pixels[i + 1] = color.G; pixels[i + 2] = color.R; pixels[i + 3] = 255; }
        var bitmap = BitmapSource.Create(16, 16, 96, 96, PixelFormats.Bgra32, null, pixels, 16 * 4);
        bitmap.Freeze();
        return bitmap;
    }

    private static string Hsl(Color c)
    {
        double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0;
        double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), l = (max + min) / 2, h = 0, s = 0;
        if (max != min)
        {
            double d = max - min;
            s = l > .5 ? d / (2 - max - min) : d / (max + min);
            h = max == r ? (g - b) / d + (g < b ? 6 : 0) : max == g ? (b - r) / d + 2 : (r - g) / d + 4;
            h *= 60;
        }
        return $"hsl({Math.Round(h)}, {Math.Round(s * 100)}%, {Math.Round(l * 100)}%)";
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
    private const int MaxBytes = 6_000_000, MaxFile = 20_000_000;
    internal static readonly int[] Limits = [10, 20, 50];
    private int maxItems = 20;
    internal int MaxItems { get => maxItems; set => maxItems = Math.Clamp(value, 5, 50); }
    internal static readonly int[] Retentions = [0, 1, 7, 30];
    internal int RetentionDays { get; set; }
    internal Func<DateTimeOffset> Clock { get; set; } = () => DateTimeOffset.Now;

    private bool Expired(ClipEntry entry) => RetentionDays > 0 && !entry.Pinned && entry.Added is { } added
        && Clock() - added > TimeSpan.FromDays(RetentionDays);
    private List<ClipEntry> entries = [];
    internal IReadOnlyList<ClipEntry> Entries => entries;
    internal static string LocalPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Kiyan", "pano.dat");

    internal void Reload()
    {
        if (path is not null) entries = ReadFile();
        if (entries.Any(Expired)) Change(list => list.RemoveAll(Expired));
    }

    internal void TogglePin(ClipEntry item) => Change(list =>
    {
        int index = list.FindIndex(item.Matches);
        if (index < 0) return;
        var updated = list[index] with { Pinned = !list[index].Pinned };
        list.RemoveAt(index);
        list.Insert(updated.Pinned ? 0 : list.Count(entry => entry.Pinned), updated);
    });

    internal void Add(ClipEntry item)
    {
        if (!item.Valid) return;
        Change(list =>
        {
            bool pinned = list.Any(entry => entry.Matches(item) && entry.Pinned);
            int pinnedCount = list.Count(entry => entry.Pinned);
            // Yeni kayıt sabitlerin yanına sığmıyorsa eskileri boşuna silme.
            if (!pinned && (pinnedCount >= MaxItems || list.Sum(entry => entry.Pinned ? entry.Size : 0) + item.Size > MaxBytes))
            {
                list.RemoveAll(Expired);
                return;
            }
            list.RemoveAll(item.Matches);
            list.Insert(pinned ? 0 : pinnedCount, item with { Added = item.Added ?? Clock(), Pinned = pinned });
            list.RemoveAll(Expired);
            while (list.Count > MaxItems || list.Sum(entry => entry.Size) > MaxBytes)
            {
                int last = list.FindLastIndex(entry => !entry.Pinned);
                list.RemoveAt(last >= 0 ? last : list.Count - 1);
            }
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
