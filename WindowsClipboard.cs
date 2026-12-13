using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;

namespace Kiyan;

internal interface IClipboard
{
    uint Sequence { get; }
    /// <summary>Panodaki içerik; birden çok dosya kopyalandıysa her dosya ayrı kayıt, yoksa tek kayıt ya da boş.</summary>
    ClipEntry[] Read();
    void Write(ClipEntry item);
}

internal sealed class WindowsClipboard : IClipboard
{
    private const string Exclude = "ExcludeClipboardContentFromMonitorProcessing";
    private const string IncludeInHistory = "CanIncludeInClipboardHistory";
    private const string Upload = "CanUploadToCloudClipboard";

    [DllImport("user32.dll")] private static extern uint GetClipboardSequenceNumber();

    [DllImport("user32.dll")] private static extern IntPtr GetClipboardOwner();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);

    public uint Sequence => GetClipboardSequenceNumber();

    /// <summary>Panosu kaydedilmeyecek uygulama adları (ör. parola yöneticileri).</summary>
    internal static string[] Exclusions { get; set; } = [];

    internal static bool IsExcludedOwner(string? processName) => processName is { Length: > 0 } name &&
        Array.Exists(Exclusions, item => item.Trim().Length > 0 &&
            (name.Equals(item.Trim(), StringComparison.OrdinalIgnoreCase) ||
             name.Equals(Path.GetFileNameWithoutExtension(item.Trim()), StringComparison.OrdinalIgnoreCase)));

    private static string? OwnerName()
    {
        IntPtr owner = GetClipboardOwner();
        if (owner == IntPtr.Zero) return null;
        GetWindowThreadProcessId(owner, out uint process);
        try { using var p = System.Diagnostics.Process.GetProcessById((int)process); return p.ProcessName; }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException) { return null; }
    }

    public ClipEntry[] Read()
    {
        if (Exclusions.Length > 0 && IsExcludedOwner(OwnerName())) return [];
        var data = Clipboard.GetDataObject();
        if (data is null || IsExcluded(data)) return [];
        if (data.GetDataPresent(DataFormats.UnicodeText, autoConvert: false)
            && ClipEntry.FromText(data.GetData(DataFormats.UnicodeText, autoConvert: false) as string) is { } text)
            return [text];
        if (Clipboard.GetImage() is { } image && ClipEntry.FromImage(image) is { } picture) return [picture];
        return Files(data);
    }

    internal const int MaxFiles = 10;

    /// <summary>Gezgin'den kopyalanan dosya ve klasörler: içerik okunmaz, yalnız yolları tutulur.</summary>
    internal static ClipEntry[] Files(IDataObject data) =>
        data.GetDataPresent(DataFormats.FileDrop, autoConvert: false) && data.GetData(DataFormats.FileDrop, autoConvert: false) is string[] paths
            ? paths.Take(MaxFiles).Select(ClipEntry.FromFile).OfType<ClipEntry>().ToArray() : [];

    internal static bool IsExcluded(IDataObject data)
    {
        if (data.GetDataPresent(Exclude, autoConvert: false)) return true;
        if (!data.GetDataPresent(IncludeInHistory, autoConvert: false)) return false;
        return data.GetData(IncludeInHistory, autoConvert: false) switch
        {
            MemoryStream bytes when bytes.Length >= 4 => BitConverter.ToUInt32(bytes.ToArray()) != 1,
            byte[] bytes when bytes.Length >= 4 => BitConverter.ToUInt32(bytes) != 1,
            _ => true
        };
    }

    internal static DataObject ToDataObject(ClipEntry item)
    {
        var data = new DataObject();
        if (item is { Kind: ClipKind.File, Text: { } path })
        {
            data.SetFileDropList(new System.Collections.Specialized.StringCollection { path });
            data.SetData(DataFormats.UnicodeText, path);
        }
        else if (item.Text is { } text) data.SetData(DataFormats.UnicodeText, text);
        else if (item.ReadImage() is { } image) data.SetImage(image);
        return data;
    }

    public void Write(ClipEntry item)
    {
        var data = ToDataObject(item);
        data.SetData(Exclude, new MemoryStream(new byte[4]));
        data.SetData(IncludeInHistory, new MemoryStream(new byte[4]));
        data.SetData(Upload, new MemoryStream(new byte[4]));
        Clipboard.SetDataObject(data, copy: true);
    }
}

internal sealed class DemoClipboard : IClipboard
{
    internal ClipEntry? Content { get; set; }
    public uint Sequence { get; private set; }
    public ClipEntry[] Read() => Content is { } item ? [item] : [];
    public void Write(ClipEntry item) { Content = item; Sequence++; }
}
