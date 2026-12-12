using System;
using System.IO;
using System.Buffers.Binary;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NAudio.Wave;

namespace Kiyan;

internal sealed record RadarResult(bool Found, string Message, string? Artist = null, string? Title = null);

/// <summary>
/// Müzik Radarı: varsayılan ses çıkışından kısa bir örnek kaydeder ve AudD (audd.io) hizmetine sorar.
/// Yalnızca kullanıcı düğmeye bastığında çalışır. Anahtar DPAPI ile şifrelenir.
/// </summary>
internal static class MusicRadar
{
    internal const int Seconds = 7;
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(25) };
    internal static string TokenPath { get; set; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Kiyan", "audd.dat");

    internal static bool HasToken => File.Exists(TokenPath);

    internal static void SaveToken(string token)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(TokenPath)!);
        File.WriteAllBytes(TokenPath, ProtectedData.Protect(Encoding.UTF8.GetBytes(token.Trim()), null, DataProtectionScope.CurrentUser));
    }

    internal static string? LoadToken()
    {
        try { return HasToken ? Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(TokenPath), null, DataProtectionScope.CurrentUser)) : null; }
        catch (Exception error) when (error is CryptographicException or IOException or UnauthorizedAccessException) { return null; }
    }

    internal static void ClearToken() { if (File.Exists(TokenPath)) File.Delete(TokenPath); }

    /// <summary>Sistem sesinden (loopback) örnek alır ve 16 bit PCM WAV olarak döndürür.</summary>
    internal static async Task<byte[]> CaptureAsync(int seconds = Seconds, CancellationToken cancel = default)
    {
        using var capture = new WasapiLoopbackCapture();
        var format = capture.WaveFormat;
        using var raw = new MemoryStream();
        var done = new TaskCompletionSource();
        capture.DataAvailable += (_, e) => raw.Write(e.Buffer, 0, e.BytesRecorded);
        capture.RecordingStopped += (_, _) => done.TrySetResult();
        capture.StartRecording();
        try { await Task.Delay(TimeSpan.FromSeconds(seconds), cancel); }
        finally
        {
            capture.StopRecording();
            await done.Task.WaitAsync(TimeSpan.FromSeconds(3));
        }
        cancel.ThrowIfCancellationRequested();
        return ToPcmWav(raw.ToArray(), format);
    }

    /// <summary>WASAPI loopback sessizken paket üretmez; boş veya neredeyse sessiz örnekleri ayırır.</summary>
    internal static bool HasAudio(byte[] wav)
    {
        int data = System.Text.Encoding.ASCII.GetString(wav).IndexOf("data", StringComparison.Ordinal);
        if (data < 0 || wav.Length < data + 8 + 4800) return false;
        long peak = 0;
        for (int i = data + 8; i + 1 < wav.Length; i += 2) peak = Math.Max(peak, Math.Abs((long)BitConverter.ToInt16(wav, i)));
        return peak > 160;
    }

    internal static byte[] ToPcmWav(byte[] data, WaveFormat format)
    {
        var target = new WaveFormat(format.SampleRate, 16, format.Channels);
        using var output = new MemoryStream();
        using (var writer = new WaveFileWriter(new IgnoreDisposeStream(output), target))
        {
            var encoding = format.AsStandardWaveFormat().Encoding;
            int bits = format.BitsPerSample;
            bool floating = encoding == WaveFormatEncoding.IeeeFloat && bits == 32;
            if (!floating && (encoding != WaveFormatEncoding.Pcm || bits is not (8 or 16 or 24 or 32)))
                throw new InvalidOperationException("Desteklenmeyen sistem ses biçimi");
            int stride = bits / 8;
            int length = data.Length - data.Length % (stride * format.Channels);
            if (bits == 16) writer.Write(data, 0, length);
            else
            {
                var pcm = new byte[length / stride * 2];
                for (int i = 0, o = 0; i < length; i += stride, o += 2)
                {
                    short value;
                    if (floating)
                    {
                        float sample = BinaryPrimitives.ReadSingleLittleEndian(data.AsSpan(i));
                        value = float.IsFinite(sample) ? (short)Math.Round(Math.Clamp(sample, -1f, 1f) * short.MaxValue) : (short)0;
                    }
                    else if (bits == 8) value = (short)((data[i] - 128) << 8);
                    // İşaretli 24/32 bit PCM için en yüksek 16 biti al. Kanal sırasını koru.
                    else value = BinaryPrimitives.ReadInt16LittleEndian(data.AsSpan(i + stride - 2));
                    BinaryPrimitives.WriteInt16LittleEndian(pcm.AsSpan(o), value);
                }
                writer.Write(pcm, 0, pcm.Length);
            }
        }
        return output.ToArray();
    }

    /// <summary>Örneği AudD'ye gönderir. Anahtar yoksa AudD'nin anahtarsız, günlük sınırlı deneme kullanımı denenir.</summary>
    internal static async Task<RadarResult> RecognizeAsync(byte[] audio, string? token, CancellationToken cancel = default, string fileName = "ornek.wav")
    {
        using var form = new MultipartFormDataContent { { new ByteArrayContent(audio), "file", fileName } };
        if (!string.IsNullOrWhiteSpace(token)) form.Add(new StringContent(token.Trim()), "api_token");
        try
        {
            using var response = await Client.PostAsync("https://api.audd.io/", form, cancel);
            return Parse(await response.Content.ReadAsStringAsync(cancel));
        }
        catch (Exception error) when (error is HttpRequestException or TaskCanceledException)
        {
            return new(false, Loc.T("Müzik Radarı hizmetine ulaşılamadı"));
        }
    }

    internal static RadarResult Parse(string json)
    {
        static string ReadText(JsonElement parent, string field) =>
            parent.ValueKind == JsonValueKind.Object && parent.TryGetProperty(field, out var value)
                && value.ValueKind == JsonValueKind.String ? value.GetString()?.Trim() ?? "" : "";

        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return new(false, Loc.T("Müzik Radarı hatası"));
            if (ReadText(root, "status") == "error")
            {
                string detail = root.TryGetProperty("error", out var error) ? ReadText(error, "error_message") : "";
                return new(false, Loc.T("Müzik Radarı hatası") + (detail.Length > 0 ? ": " + detail : ""));
            }
            if (!root.TryGetProperty("result", out var result)) return new(false, Loc.T("Müzik Radarı hatası"));
            string artist = ReadText(result, "artist");
            string title = ReadText(result, "title");
            return title.Length == 0 ? new(false, Loc.T("Şarkı tanınamadı"))
                : new(true, artist.Length == 0 ? title : $"{artist} — {title}", artist, title);
        }
        catch (JsonException) { return new(false, Loc.T("Müzik Radarı hatası")); }
    }

    private sealed class IgnoreDisposeStream(Stream inner) : Stream
    {
        public override bool CanRead => inner.CanRead;
        public override bool CanSeek => inner.CanSeek;
        public override bool CanWrite => inner.CanWrite;
        public override long Length => inner.Length;
        public override long Position { get => inner.Position; set => inner.Position = value; }
        public override void Flush() => inner.Flush();
        public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);
        public override long Seek(long offset, SeekOrigin origin) => inner.Seek(offset, origin);
        public override void SetLength(long value) => inner.SetLength(value);
        public override void Write(byte[] buffer, int offset, int count) => inner.Write(buffer, offset, count);
        protected override void Dispose(bool disposing) { Flush(); }
    }
}
