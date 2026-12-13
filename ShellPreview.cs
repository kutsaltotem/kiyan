using System;
using System.Collections.Concurrent;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Kiyan;

/// <summary>
/// Dosyanın Gezgin'deki görünümü: resim, video ya da belgede küçük önizleme, diğerlerinde ve klasörde büyük ve net simge.
/// Önizleme üretmek sürebildiği için arka plan iş parçacığından (Binding IsAsync) çağrılır; sonuç dondurulmuştur.
/// </summary>
internal static class ShellPreview
{
    // 192 dpi: kartta yarı boyutta (önizleme en çok 152×88, simge 56) çizilir, ölçekli ekranda da net kalır.
    private const int Dpi = 192, ThumbWidth = 304, ThumbHeight = 176, IconSize = 112, MaxCached = 64;
    private const int IconOnly = 0x4, ThumbnailOnly = 0x8;
    private static readonly ConcurrentDictionary<string, BitmapSource?> cache = new(StringComparer.OrdinalIgnoreCase);

    internal static BitmapSource? For(string path)
    {
        string key;
        try
        {
            if (!File.Exists(path) && !Directory.Exists(path)) return null;
            key = path + "|" + File.GetLastWriteTimeUtc(path).Ticks;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { return null; }
        if (cache.TryGetValue(key, out var known)) return known;
        if (cache.Count >= MaxCached) cache.Clear();
        return cache[key] = Load(path);
    }

    private static BitmapSource? Load(string path)
    {
        IShellItemImageFactory? factory = null;
        try
        {
            var id = typeof(IShellItemImageFactory).GUID;
            if (SHCreateItemFromParsingName(path, IntPtr.Zero, ref id, out factory) != 0 || factory is null) return null;
            return Image(factory, ThumbWidth, ThumbHeight, ThumbnailOnly) ?? Image(factory, IconSize, IconSize, IconOnly);
        }
        catch (Exception error) when (error is COMException or InvalidCastException or ArgumentException) { return null; }
        finally { if (factory is not null) Marshal.ReleaseComObject(factory); }
    }

    private static BitmapSource? Image(IShellItemImageFactory factory, int width, int height, int flags)
    {
        if (factory.GetImage(new Size { Width = width, Height = height }, flags, out IntPtr bitmap) != 0 || bitmap == IntPtr.Zero) return null;
        IntPtr screen = IntPtr.Zero;
        try
        {
            if (GetObject(bitmap, Marshal.SizeOf<BitmapInfo>(), out var info) == 0 || info.Width <= 0 || info.Height <= 0) return null;
            // Eksi yükseklik: satırlar üstten alta. Saydamlık korunsun diye pikseller doğrudan okunur.
            var header = new BitmapHeader { Size = Marshal.SizeOf<BitmapHeader>(), Width = info.Width, Height = -info.Height, Planes = 1, Bits = 32 };
            var pixels = new byte[info.Width * info.Height * 4];
            screen = GetDC(IntPtr.Zero);
            if (GetDIBits(screen, bitmap, 0, (uint)info.Height, pixels, ref header, 0) == 0) return null;
            bool alpha = false;
            for (int i = 3; i < pixels.Length && !alpha; i += 4) alpha = pixels[i] != 0;
            var source = BitmapSource.Create(info.Width, info.Height, Dpi, Dpi, alpha ? PixelFormats.Pbgra32 : PixelFormats.Bgr32, null, pixels, info.Width * 4);
            source.Freeze();
            return source;
        }
        finally
        {
            if (screen != IntPtr.Zero) _ = ReleaseDC(IntPtr.Zero, screen);
            DeleteObject(bitmap);
        }
    }

    [StructLayout(LayoutKind.Sequential)] private struct Size { public int Width, Height; }
    [StructLayout(LayoutKind.Sequential)] private struct BitmapInfo { public int Type, Width, Height, WidthBytes; public ushort Planes, Bits; public IntPtr Pixels; }
    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapHeader { public int Size, Width, Height; public ushort Planes, Bits; public uint Compression, ImageSize; public int X, Y; public uint Used, Important; }

    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItemImageFactory { [PreserveSig] int GetImage(Size size, int flags, out IntPtr bitmap); }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHCreateItemFromParsingName(string path, IntPtr context, ref Guid id, [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory? item);
    [DllImport("gdi32.dll", EntryPoint = "GetObjectW")] private static extern int GetObject(IntPtr handle, int size, out BitmapInfo info);
    [DllImport("gdi32.dll")] private static extern int GetDIBits(IntPtr dc, IntPtr bitmap, uint start, uint lines, byte[] pixels, ref BitmapHeader info, uint usage);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr handle);
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr window);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr window, IntPtr dc);
}
