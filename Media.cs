using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Media.Control;

namespace Kiyan;

internal enum MediaAction { Previous, Toggle, Next }

internal record Track(string Title, string Detail, bool Playing = false, bool CanPrevious = false,
    bool CanToggle = false, bool CanNext = false, ImageSource? Artwork = null);

internal interface IMedia
{
    Task<Track> ReadAsync();
    Task<bool> SendAsync(MediaAction action);
}

internal sealed class WindowsMedia : IMedia
{
    private GlobalSystemMediaTransportControlsSessionManager? manager;
    private GlobalSystemMediaTransportControlsSession? displayedSession;
    private string artworkKey = "";
    private ImageSource? artwork;

    internal async Task<bool> ProbeAsync()
    {
        manager ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
        return manager is not null;
    }

    public async Task<Track> ReadAsync()
    {
        await ProbeAsync();
        var session = manager!.GetCurrentSession();
        if (session is null)
        {
            displayedSession = null;
            artworkKey = "";
            artwork = null;
            return new("Etkin medya yok", "Bir oynatıcıda müzik veya video başlat");
        }

        var entry = await session.TryGetMediaPropertiesAsync();
        var playback = session.GetPlaybackInfo();
        var controls = playback?.Controls;
        var key = string.Join("\n", session.SourceAppUserModelId, entry.Title, entry.Artist, entry.AlbumTitle);
        if (artworkKey != key || !Equals(displayedSession, session))
        {
            artwork = null;
            if (entry.Thumbnail is not null)
            {
                try
                {
                    using var stream = await entry.Thumbnail.OpenReadAsync();
                    if (stream.Size is > 0 and <= 8388608)
                    {
                        using var input = stream.AsStreamForRead();
                        var picture = new BitmapImage();
                        picture.BeginInit();
                        picture.CacheOption = BitmapCacheOption.OnLoad;
                        picture.DecodePixelWidth = 180;
                        picture.StreamSource = input;
                        picture.EndInit();
                        picture.Freeze();
                        artwork = picture;
                    }
                }
                catch (Exception error) when (error is IOException or ArgumentException or NotSupportedException or
                    System.Runtime.InteropServices.COMException or FileFormatException) { }
            }
            artworkKey = key;
        }

        displayedSession = session;
        string detail = string.IsNullOrWhiteSpace(entry.Artist) ? "Windows medya oturumu" : entry.Artist;
        return new(string.IsNullOrWhiteSpace(entry.Title) ? "Medya oynatılıyor" : entry.Title, detail,
            playback?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
            controls?.IsPreviousEnabled == true,
            controls?.IsPlayPauseToggleEnabled == true || (playback?.PlaybackStatus ==
                GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing ? controls?.IsPauseEnabled == true : controls?.IsPlayEnabled == true),
            controls?.IsNextEnabled == true, artwork);
    }

    public async Task<bool> SendAsync(MediaAction action)
    {
        var session = displayedSession;
        if (session is null) return false;
        var playback = session.GetPlaybackInfo();
        return action switch
        {
            MediaAction.Previous => await session.TrySkipPreviousAsync(),
            MediaAction.Next => await session.TrySkipNextAsync(),
            _ when playback?.Controls.IsPlayPauseToggleEnabled == true => await session.TryTogglePlayPauseAsync(),
            _ when playback?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing => await session.TryPauseAsync(),
            _ => await session.TryPlayAsync()
        };
    }
}

internal sealed class DemoMedia : IMedia
{
    private static readonly string[] Titles = ["Kıyı Işıkları", "Cam Dalga", "Geceye Doğru"];
    private int index;
    private bool playing = true;

    public Task<Track> ReadAsync() => Task.FromResult(new Track(Titles[index], "Sentetik demo · Kiyan", playing, true, true, true));
    public Task<bool> SendAsync(MediaAction action)
    {
        switch (action)
        {
            case MediaAction.Previous: index = (index + Titles.Length - 1) % Titles.Length; break;
            case MediaAction.Next: index = (index + 1) % Titles.Length; break;
            case MediaAction.Toggle: playing = !playing; break;
        }
        return Task.FromResult(true);
    }
}
