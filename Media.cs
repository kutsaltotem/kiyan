using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Media.Control;
using RepeatMode = Windows.Media.MediaPlaybackAutoRepeatMode;

namespace Kiyan;

internal enum MediaAction { Previous, Toggle, Next, Stop, ShuffleOn, ShuffleOff, RepeatOff, RepeatTrack, RepeatList }

internal record Track(string Title, string Detail, bool Playing = false, bool CanPrevious = false,
    bool CanToggle = false, bool CanNext = false, ImageSource? Artwork = null, double Position = 0, double Duration = 0,
    bool CanSeek = false, int Sources = 0, bool CanStop = false, bool CanOpenSource = false, string App = "", double PlaybackRate = 1,
    bool? Shuffle = null, RepeatMode? Repeat = null, bool CanSetRate = false, long SessionId = 0);

internal readonly record struct PlaybackClock(double Position, long Stamp, double Rate)
{
    internal static double EffectiveRate(bool playing, double? rate) =>
        !playing ? 0 : rate is double value && double.IsFinite(value) ? value : 1;

    internal double At(long now) => Position + Math.Max(0, now - Stamp) / 1000d * Rate;
}

internal enum ArtworkStep { Keep, KeepAndReload, KeepSameAlbum, Clear }

/// <summary>
/// Bir oturumun ham parça kimliği. Gerçek parça değişimini aynı parçanın metadata yenilemesinden ayırır:
/// aynı oynatıcıda başlık ya da sanatçı yalnızca bir tarafta boşsa (sonradan geldi/geçici silindi) parça aynıdır.
/// </summary>
internal readonly record struct MediaIdentity(string App, string Title, string Artist, string Album)
{
    internal bool SameTrackAs(MediaIdentity other)
    {
        if (App != other.App) return false;
        if (Title == other.Title && Artist == other.Artist) return true;
        bool titleFits = Title == other.Title || Title.Length == 0 || other.Title.Length == 0;
        bool artistFits = Artist == other.Artist || Artist.Length == 0 || other.Artist.Length == 0;
        return titleFits && artistFits && (Title.Length > 0 && Title == other.Title || Artist.Length > 0 && Artist == other.Artist);
    }

    /// <summary>
    /// Kapak için ne yapılacağı. Farklı oturum ya da yeni parça kapağı temizler; aynı sanatçı ve albümden yeni parça
    /// mevcut kapağı tutar (boş kare ve vurgu rengi titremesi olmaz); aynı parçanın yenilemesi kapağı korur,
    /// yalnızca dolu albüm adı başka bir dolu ada değişirse yeniden okur.
    /// </summary>
    internal static ArtworkStep Step(MediaIdentity? shown, MediaIdentity next, bool sameSession, bool hasArtwork)
    {
        if (shown is not { } before || !sameSession || before.App != next.App) return ArtworkStep.Clear;
        if (before == next) return ArtworkStep.Keep;
        if (before.SameTrackAs(next))
            return before.Album.Length > 0 && next.Album.Length > 0 && before.Album != next.Album
                ? ArtworkStep.KeepAndReload : ArtworkStep.Keep;
        return hasArtwork && next.Album.Length > 0 && next.Album == before.Album && next.Artist.Length > 0 && next.Artist == before.Artist
            ? ArtworkStep.KeepSameAlbum : ArtworkStep.Clear;
    }
}

/// <summary>Panelde gösterilen parçalar arasında gerçek değişim mi, metadata yenilemesi mi?</summary>
internal static class TrackChange
{
    internal const string UntitledTitle = "Medya oynatılıyor";
    internal const string NoArtistDetail = "Windows medya oturumu";

    internal static bool ShouldNotify(Track? shown, Track next) =>
        shown is { Sources: 0 } && next.Sources > 0 || IsNewTrack(shown, next);

    internal static bool IsNewTrack(Track? shown, Track? next) =>
        shown is { Sources: > 0 } && next is { Sources: > 0 } && !Identity(shown).SameTrackAs(Identity(next));

    private static MediaIdentity Identity(Track track) => new(track.App,
        track.Title == UntitledTitle ? "" : track.Title, track.Detail == NoArtistDetail ? "" : track.Detail, "");
}

internal interface IMedia
{
    Task<Track> ReadAsync();
    Task<bool> SendAsync(MediaAction action);
    Task<bool> SeekAsync(double seconds);
    Task<bool> SetRateAsync(double rate);
    Task<bool> NextSourceAsync();
    bool OpenSource();
}

internal sealed class WindowsMedia : IMedia
{
    private GlobalSystemMediaTransportControlsSessionManager? manager;
    private GlobalSystemMediaTransportControlsSession? displayedSession;
    private GlobalSystemMediaTransportControlsSession? chosenSession;
    private long sessionId;
    private MediaIdentity? artworkIdentity;
    private ImageSource? artwork;
    // Kapak bu parça için okundu mu? Okunmadıysa küçük resim sonradan gelince tekrar denenir.
    private bool artworkSettled;
    private int artworkTries;
    private const int ArtworkTriesPerTrack = 3;

    private static readonly TimeSpan ReadTimeout = TimeSpan.FromSeconds(5);

    internal async Task<bool> ProbeAsync()
    {
        manager ??= await MediaRequest.RunAsync(token => GlobalSystemMediaTransportControlsSessionManager.RequestAsync().AsTask(token), ReadTimeout);
        return manager is not null;
    }

    public async Task<Track> ReadAsync()
    {
        try { return await ReadSessionAsync(); }
        catch (Exception error) when (error is System.Runtime.InteropServices.COMException or TimeoutException
            or OperationCanceledException or ObjectDisposedException)
        {
            manager = null;
            chosenSession = displayedSession = null;
            artworkIdentity = null;
            artwork = null;
            throw;
        }
    }

    private async Task<Track> ReadSessionAsync()
    {
        if (!await ProbeAsync()) throw new InvalidOperationException("SMTC");
        var sessions = manager!.GetSessions();
        chosenSession = sessions.FirstOrDefault(candidate => Equals(candidate, chosenSession));
        var session = chosenSession ?? manager.GetCurrentSession() ?? sessions.FirstOrDefault();
        if (session is null)
        {
            displayedSession = null;
            artworkIdentity = null;
            artwork = null;
            artworkSettled = false;
            return new("Etkin medya yok", "Bir oynatıcıda müzik veya video başlat");
        }

        var entry = await MediaRequest.RunAsync(token => session.TryGetMediaPropertiesAsync().AsTask(token), ReadTimeout)
            ?? throw new InvalidOperationException("SMTC metadata");
        var playback = session.GetPlaybackInfo();
        var controls = playback?.Controls;
        var identity = new MediaIdentity(session.SourceAppUserModelId ?? "", entry.Title ?? "", entry.Artist ?? "", entry.AlbumTitle ?? "");
        switch (MediaIdentity.Step(artworkIdentity, identity, Equals(displayedSession, session), artwork is not null))
        {
            case ArtworkStep.Clear: artwork = null; artworkSettled = false; artworkTries = 0; break;
            case ArtworkStep.KeepAndReload: artworkSettled = false; artworkTries = 0; break;
            case ArtworkStep.KeepSameAlbum: artworkSettled = true; break;
        }
        artworkIdentity = identity;
        // Windows küçük resmi çoğu zaman başlıktan bir okuma sonra verir; eskiden ilk okumada yoksa parça boyunca
        // kapak hiç gelmiyordu. Boş okumalar sayılmaz, bozuk görsel en fazla üç kez denenir.
        if (!artworkSettled && entry.Thumbnail is not null && artworkTries < ArtworkTriesPerTrack)
        {
            artworkTries++;
            if (await LoadArtworkAsync(entry.Thumbnail) is { } loaded)
            {
                artwork = loaded;
                artworkSettled = true;
            }
        }

        if (!Equals(displayedSession, session)) sessionId++;
        displayedSession = session;
        string detail = string.IsNullOrWhiteSpace(entry.Artist) ? TrackChange.NoArtistDetail : entry.Artist;
        var timeline = session.GetTimelineProperties();
        double duration = Math.Max(0, (timeline.EndTime - timeline.StartTime).TotalSeconds);
        double offset = (timeline.Position - timeline.StartTime).TotalSeconds;
        bool playing = playback?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
        double rate = PlaybackClock.EffectiveRate(playing, playback?.PlaybackRate);
        if (playing) offset += Math.Clamp((DateTimeOffset.UtcNow - timeline.LastUpdatedTime).TotalSeconds, 0, 120) * rate;
        return new(string.IsNullOrWhiteSpace(entry.Title) ? TrackChange.UntitledTitle : entry.Title, detail,
            playing,
            controls?.IsPreviousEnabled == true,
            controls?.IsPlayPauseToggleEnabled == true || (playback?.PlaybackStatus ==
                GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing ? controls?.IsPauseEnabled == true : controls?.IsPlayEnabled == true),
            controls?.IsNextEnabled == true, artwork, Math.Clamp(offset, 0, duration), duration,
            controls?.IsPlaybackPositionEnabled == true && duration > 0, sessions.Count,
            controls?.IsStopEnabled == true, !string.IsNullOrWhiteSpace(session.SourceAppUserModelId),
            MediaSourceApp.ShortName(session.SourceAppUserModelId), PlaybackClock.EffectiveRate(true, playback?.PlaybackRate),
            controls?.IsShuffleEnabled == true ? playback?.IsShuffleActive : null,
            controls?.IsRepeatEnabled == true ? playback?.AutoRepeatMode : null,
            controls?.IsPlaybackRateEnabled == true, sessionId);
    }

    private static async Task<ImageSource?> LoadArtworkAsync(Windows.Storage.Streams.IRandomAccessStreamReference thumbnail)
    {
        try
        {
            using var stream = await MediaRequest.RunAsync(token => thumbnail.OpenReadAsync().AsTask(token), TimeSpan.FromSeconds(2));
            if (stream.Size is not (> 0 and <= 8388608)) return null;
            using var input = stream.AsStreamForRead();
            var picture = new BitmapImage();
            picture.BeginInit();
            picture.CacheOption = BitmapCacheOption.OnLoad;
            picture.DecodePixelWidth = 180;
            picture.StreamSource = input;
            picture.EndInit();
            picture.Freeze();
            return picture;
        }
        catch (Exception error) when (error is IOException or ArgumentException or NotSupportedException or
            System.Runtime.InteropServices.COMException or FileFormatException or TimeoutException or OperationCanceledException or ObjectDisposedException)
        {
            return null;
        }
    }

    public bool OpenSource() => MediaSourceApp.UseInstalledSource(displayedSession?.SourceAppUserModelId, open: true);

    public async Task<bool> NextSourceAsync()
    {
        if (!await ProbeAsync()) throw new InvalidOperationException("SMTC");
        var sessions = manager!.GetSessions();
        if (sessions.Count < 2) return false;
        int index = Array.FindIndex(sessions.ToArray(), item => Equals(item, displayedSession));
        chosenSession = sessions[(index + 1) % sessions.Count];
        return true;
    }

    // Oynat/duraklat ve atlama yinelenirse istenmeyen ikinci bir işlem olur.
    private static Task<bool> SendOnceAsync(Windows.Foundation.IAsyncOperation<bool> operation) =>
        MediaRequest.RunAsync(token => operation.AsTask(token), TimeSpan.FromSeconds(4));

    public async Task<bool> SetRateAsync(double rate)
    {
        var session = displayedSession;
        return rate is >= .5 and <= 2 && session?.GetPlaybackInfo()?.Controls.IsPlaybackRateEnabled == true
            && await SendOnceAsync(session.TryChangePlaybackRateAsync(rate));
    }

    public async Task<bool> SeekAsync(double seconds)
    {
        var session = displayedSession;
        if (session is null || session.GetPlaybackInfo()?.Controls.IsPlaybackPositionEnabled != true) return false;
        var timeline = session.GetTimelineProperties();
        var lower = timeline.MinSeekTime > timeline.StartTime ? timeline.MinSeekTime : timeline.StartTime;
        var upper = timeline.MaxSeekTime > lower && timeline.MaxSeekTime < timeline.EndTime ? timeline.MaxSeekTime : timeline.EndTime;
        var position = timeline.StartTime + TimeSpan.FromSeconds(Math.Max(0, seconds));
        return upper > lower && await SendOnceAsync(session.TryChangePlaybackPositionAsync(Math.Clamp(position.Ticks, lower.Ticks, upper.Ticks)));
    }

    public async Task<bool> SendAsync(MediaAction action)
    {
        var session = displayedSession;
        if (session is null) return false;
        var playback = session.GetPlaybackInfo();
        return action switch
        {
            MediaAction.ShuffleOn or MediaAction.ShuffleOff => playback?.Controls.IsShuffleEnabled == true
                && await SendOnceAsync(session.TryChangeShuffleActiveAsync(action == MediaAction.ShuffleOn)),
            MediaAction.RepeatOff or MediaAction.RepeatList or MediaAction.RepeatTrack => playback?.Controls.IsRepeatEnabled == true
                && await SendOnceAsync(session.TryChangeAutoRepeatModeAsync(action switch
                {
                    MediaAction.RepeatTrack => RepeatMode.Track,
                    MediaAction.RepeatList => RepeatMode.List,
                    _ => RepeatMode.None
                })),
            MediaAction.Previous => await SendOnceAsync(session.TrySkipPreviousAsync()),
            MediaAction.Next => await SendOnceAsync(session.TrySkipNextAsync()),
            MediaAction.Stop => playback?.Controls.IsStopEnabled == true && await SendOnceAsync(session.TryStopAsync()),
            _ when playback?.Controls.IsPlayPauseToggleEnabled == true => await SendOnceAsync(session.TryTogglePlayPauseAsync()),
            _ when playback?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing => await SendOnceAsync(session.TryPauseAsync()),
            _ => await SendOnceAsync(session.TryPlayAsync())
        };
    }
}

internal sealed class DemoMedia : IMedia
{
    private static readonly string[] Titles = ["Kıyı Işıkları", "Cam Dalga", "Geceye Doğru"];
    private int index;
    private bool playing = true;
    private bool alternate;
    private bool shuffle;
    private RepeatMode repeat;
    private double position = 42;
    private double speed = 1;
    private long sessionId;
    internal string? LastOpenedSource { get; private set; }
    internal bool HasSession { get; set; } = true;
    internal ImageSource? DemoArtwork { get; set; }

    public Task<Track> ReadAsync() => Task.FromResult(HasSession
        ? new Track(alternate ? "Akşam Sinyali" : Titles[index], "Sentetik demo · Kiyan", playing, true, true, true,
            Artwork: DemoArtwork, Position: position, Duration: 185, CanSeek: true, Sources: 2, CanStop: true, CanOpenSource: true, App: alternate ? "Radyo" : "Demo",
            Shuffle: alternate ? null : shuffle, Repeat: alternate ? null : repeat,
            PlaybackRate: alternate ? 1 : speed, CanSetRate: !alternate, SessionId: sessionId)
        : new Track("Etkin medya yok", "Sentetik demo · Kiyan"));

    public bool OpenSource()
    {
        LastOpenedSource = alternate ? "Akşam Sinyali" : Titles[index];
        return true;
    }

    public Task<bool> SetRateAsync(double rate)
    {
        if (alternate || !(rate is >= .5 and <= 2)) return Task.FromResult(false);
        speed = rate;
        return Task.FromResult(true);
    }

    public Task<bool> SeekAsync(double seconds)
    {
        position = Math.Clamp(seconds, 0, 185);
        return Task.FromResult(true);
    }

    public Task<bool> NextSourceAsync()
    {
        sessionId++;
        alternate = !alternate;
        position = 0;
        return Task.FromResult(true);
    }
    public Task<bool> SendAsync(MediaAction action)
    {
        switch (action)
        {
            case MediaAction.ShuffleOn: shuffle = true; break;
            case MediaAction.ShuffleOff: shuffle = false; break;
            case MediaAction.RepeatOff: repeat = RepeatMode.None; break;
            case MediaAction.RepeatTrack: repeat = RepeatMode.Track; break;
            case MediaAction.RepeatList: repeat = RepeatMode.List; break;
            case MediaAction.Previous: index = (index + Titles.Length - 1) % Titles.Length; break;
            case MediaAction.Next: index = (index + 1) % Titles.Length; break;
            case MediaAction.Toggle: playing = !playing; break;
            case MediaAction.Stop: playing = false; position = 0; break;
        }
        return Task.FromResult(true);
    }
}
