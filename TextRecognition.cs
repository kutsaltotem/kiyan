using System;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading.Tasks;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

namespace Kiyan;

/// <summary>Windows'un yerleşik, çevrimdışı OCR'ı ile görseldeki metni okur. Ağ kullanılmaz.</summary>
internal static class TextRecognition
{
    internal sealed record Result(string Text, int Lines, string Language);

    internal static string AvailableLanguages =>
        string.Join(", ", OcrEngine.AvailableRecognizerLanguages.Select(language => language.LanguageTag));

    internal static async Task<Result?> ReadAsync(byte[] png)
    {
        var engine = OcrEngine.TryCreateFromUserProfileLanguages()
            ?? OcrEngine.AvailableRecognizerLanguages.Select(OcrEngine.TryCreateFromLanguage).FirstOrDefault(found => found is not null);
        if (engine is null) return null;
        using var stream = new InMemoryRandomAccessStream();
        await stream.WriteAsync(png.AsBuffer());
        stream.Seek(0);
        var decoder = await BitmapDecoder.CreateAsync(stream);
        // OCR motoru en fazla OcrEngine.MaxImageDimension piksel kabul eder; büyük görseli küçült.
        uint largest = Math.Max(decoder.PixelWidth, decoder.PixelHeight);
        var transform = new BitmapTransform();
        if (largest > OcrEngine.MaxImageDimension)
        {
            double scale = (double)OcrEngine.MaxImageDimension / largest;
            transform.ScaledWidth = (uint)(decoder.PixelWidth * scale);
            transform.ScaledHeight = (uint)(decoder.PixelHeight * scale);
        }
        using var bitmap = await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied,
            transform, ExifOrientationMode.RespectExifOrientation, ColorManagementMode.DoNotColorManage);
        var result = await engine.RecognizeAsync(bitmap);
        string text = string.Join(Environment.NewLine, result.Lines.Select(line => line.Text)).Trim();
        return new(text, result.Lines.Count, engine.RecognizerLanguage.LanguageTag);
    }
}
