using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;

namespace Kiyan;

internal interface IClipboard
{
    uint Sequence { get; }
    ClipEntry? Read();
    void Write(ClipEntry item);
}

internal sealed class WindowsClipboard : IClipboard
{
    private const string Exclude = "ExcludeClipboardContentFromMonitorProcessing";
    private const string IncludeInHistory = "CanIncludeInClipboardHistory";
    private const string Upload = "CanUploadToCloudClipboard";

    [DllImport("user32.dll")] private static extern uint GetClipboardSequenceNumber();

    public uint Sequence => GetClipboardSequenceNumber();

    public ClipEntry? Read()
    {
        var data = Clipboard.GetDataObject();
        if (data is null || IsExcluded(data)) return null;
        if (data.GetDataPresent(DataFormats.UnicodeText, autoConvert: false)
            && ClipEntry.FromText(data.GetData(DataFormats.UnicodeText, autoConvert: false) as string) is { } text)
            return text;
        return Clipboard.GetImage() is { } image ? ClipEntry.FromImage(image) : null;
    }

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
        if (item.Text is { } text) data.SetData(DataFormats.UnicodeText, text);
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
    public ClipEntry? Read() => Content;
    public void Write(ClipEntry item) { Content = item; Sequence++; }
}
