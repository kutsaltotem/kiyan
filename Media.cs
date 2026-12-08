using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Media.Control;

namespace Kiyan;

internal enum MediaAction { Previous, Toggle, Next, Stop }

internal record Track(string Title, string Detail, bool Playing = false, bool CanPrevious = false,
    bool CanToggle = false, bool CanNext = false, ImageSource? Artwork = null, double Position = 0, double Duration = 0,
    bool CanSeek = false, int Sources = 0, bool CanStop = false, bool CanOpenSource = false, string App = "");

internal interface IMedia
{
    Task<Track> ReadAsync();
    Task<bool> SendAsync(MediaAction action);
    Task<bool> SeekAsync(double seconds);
    Task<bool> NextSourceAsync();
    bool OpenSource();
}

internal sealed class WindowsMedia : IMedia
{
    private GlobalSystemMediaTransportControlsSessionManager? manager;
    private GlobalSystemMediaTransportControlsSession? displayedSession;
    private GlobalSystemMediaTransportControlsSession? chosenSession;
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
        var sessions = manager!.GetSessions();
        chosenSession = sessions.FirstOrDefault(candidate => Equals(candidate, chosenSession));
        var session = chosenSession ?? manager.GetCurrentSession() ?? sessions.FirstOrDefault();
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
        var timeline = session.GetTimelineProperties();
        double duration = Math.Max(0, (timeline.EndTime - timeline.StartTime).TotalSeconds);
        double offset = (timeline.Position - timeline.StartTime).TotalSeconds;
        if (playback?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
            offset += Math.Clamp((DateTimeOffset.UtcNow - timeline.LastUpdatedTime).TotalSeconds, 0, 120)
                * (playback.PlaybackRate ?? 1);
        return new(string.IsNullOrWhiteSpace(entry.Title) ? "Medya oynatılıyor" : entry.Title, detail,
            playback?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
            controls?.IsPreviousEnabled == true,
            controls?.IsPlayPauseToggleEnabled == true || (playback?.PlaybackStatus ==
                GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing ? controls?.IsPauseEnabled == true : controls?.IsPlayEnabled == true),
            controls?.IsNextEnabled == true, artwork, Math.Clamp(offset, 0, duration), duration,
            controls?.IsPlaybackPositionEnabled == true && duration > 0, sessions.Count,
            controls?.IsStopEnabled == true, !string.IsNullOrWhiteSpace(session.SourceAppUserModelId),
            MediaSourceApp.ShortName(session.SourceAppUserModelId));
    }

    public bool OpenSource() => MediaSourceApp.UseInstalledSource(displayedSession?.SourceAppUserModelId, open: true);

    public async Task<bool> NextSourceAsync()
    {
        await ProbeAsync();
        var sessions = manager!.GetSessions();
        if (sessions.Count < 2) return false;
        int index = Array.FindIndex(sessions.ToArray(), item => Equals(item, displayedSession));
        chosenSession = sessions[(index + 1) % sessions.Count];
        return true;
    }

    public async Task<bool> SeekAsync(double seconds)
    {
        var session = displayedSession;
        if (session is null || session.GetPlaybackInfo()?.Controls.IsPlaybackPositionEnabled != true) return false;
        var timeline = session.GetTimelineProperties();
        var lower = timeline.MinSeekTime > timeline.StartTime ? timeline.MinSeekTime : timeline.StartTime;
        var upper = timeline.MaxSeekTime > lower && timeline.MaxSeekTime < timeline.EndTime ? timeline.MaxSeekTime : timeline.EndTime;
        var position = timeline.StartTime + TimeSpan.FromSeconds(Math.Max(0, seconds));
        return upper > lower && await session.TryChangePlaybackPositionAsync(Math.Clamp(position.Ticks, lower.Ticks, upper.Ticks));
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
            MediaAction.Stop => playback?.Controls.IsStopEnabled == true && await session.TryStopAsync(),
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
    private bool alternate;
    private double position = 42;
    internal string? LastOpenedSource { get; private set; }
    internal bool HasSession { get; set; } = true;
    internal ImageSource? DemoArtwork { get; set; }

    public Task<Track> ReadAsync() => Task.FromResult(HasSession
        ? new Track(alternate ? "Akşam Sinyali" : Titles[index], "Sentetik demo · Kiyan", playing, true, true, true,
            Artwork: DemoArtwork, Position: position, Duration: 185, CanSeek: true, Sources: 2, CanStop: true, CanOpenSource: true, App: alternate ? "Radyo" : "Demo")
        : new Track("Etkin medya yok", "Sentetik demo · Kiyan"));

    public bool OpenSource()
    {
        LastOpenedSource = alternate ? "Akşam Sinyali" : Titles[index];
        return true;
    }

    public Task<bool> SeekAsync(double seconds)
    {
        position = Math.Clamp(seconds, 0, 185);
        return Task.FromResult(true);
    }

    public Task<bool> NextSourceAsync()
    {
        alternate = !alternate;
        position = 0;
        return Task.FromResult(true);
    }
    public Task<bool> SendAsync(MediaAction action)
    {
        switch (action)
        {
            case MediaAction.Previous: index = (index + Titles.Length - 1) % Titles.Length; break;
            case MediaAction.Next: index = (index + 1) % Titles.Length; break;
            case MediaAction.Toggle: playing = !playing; break;
            case MediaAction.Stop: playing = false; position = 0; break;
        }
        return Task.FromResult(true);
    }
}
