using System;
using System.IO;
using System.Text.Json;

namespace Kiyan;

internal enum DockEdge { Top, Left, Right, Bottom }
internal enum ColorMode { Dark, Light, Windows }
internal enum IdleClockStyle { Off, Bold, Dots, Classic }
internal enum TabAppearance { Labels, Icons, Dots, Hidden }
internal enum DeskColor { White, Mint, Blue, Amber }
internal enum SurfaceStyle { Black, Graphite, Glass, Rose, Lavender, Peach, Sakura }
internal enum SeekStyle { Classic, Wave, Equalizer }
internal enum DeskClockStyle { Minimal, Flip, Dots, Editorial }
internal enum PetKind { None, Cat, Dog, Robot, Bunny }
internal enum IdleWidget { Clock, Battery, Cpu, None, Memory }

internal record OverlayPreferences(string Monitor = "", DockEdge Edge = DockEdge.Top, ColorMode Colors = ColorMode.Dark,
    string?[]? ShortcutPaths = null, bool EdgeTrigger = false, bool CaptureClipboard = false,
    ShakeSensitivity Shake = ShakeSensitivity.Off, AccentChoice Accent = AccentChoice.Mint,
    TopShape Shape = TopShape.Capsule, bool VisibilityHotkey = false,
    bool DoubleClickToExpand = false, EdgeResponse HoverResponse = EdgeResponse.Balanced,
    bool ArtworkAmbience = false, IdleClockStyle Clock = IdleClockStyle.Off, bool ClockWhilePlaying = false,
    int TopOffset = 0, int BottomOffset = 0, bool ThinLine = false, bool DoubleClickThinLine = false,
    TabAppearance Tabs = TabAppearance.Icons, SurfaceStyle Surface = SurfaceStyle.Black,
    SeekStyle Seek = SeekStyle.Classic, int SideOffset = 0, int LineThickness = 4, bool AutoRetract = true,
    bool TrackPopup = false, bool TimerSound = true, bool LaunchAtStartup = false, int ClipLimit = 20,
    bool DesktopClock = false, DeskClockStyle DeskStyle = DeskClockStyle.Minimal, int DeskScale = 100,
    bool DeskSeconds = true, bool DeskDate = true, bool DeskLocked = false, int DeskLeft = int.MinValue, int DeskTop = int.MinValue,
    bool VolumeOsd = true, bool DeviceNotice = true, PetKind Pet = PetKind.None, bool Lyrics = false, bool LyricsCompact = false,
    bool BrightnessOsd = true, bool HideWindowsOsd = false, bool Taskbar = false, DockEdge TaskbarEdge = DockEdge.Bottom,
    int TaskbarScale = 100, bool TaskbarFloating = true, bool TaskbarReserve = false, bool TaskbarAllScreens = false,
    bool TaskbarHideFullscreen = true, bool TaskbarPreviews = true, bool TaskbarMagnify = true, bool TaskbarMedia = true,
    bool FollowCursor = false, bool StaggeredMotion = false, bool TimerTabOn = true, bool ClipboardTabOn = true, bool LaunchTabOn = true,
    bool IdleHide = false, bool IdleThin = false, int EdgeZone = 4, bool HideFullscreen = true, bool Clock24 = true,
    DeskColor DeskInk = DeskColor.White, bool DeskGlass = false, string? DropFolder = null, int ClipRetention = 0,
    string ClipExclusions = "", int TextScale = 100, bool WelcomeShown = false,
    uint HotkeyModifiers = OverlayHotkey.Alt, uint HotkeyKey = OverlayHotkey.KeyH, int LaunchSlots = Shortcuts.DefaultSlots,
    UiLanguage Language = UiLanguage.Turkish, bool MusicRadarOn = true, bool TrayHintShown = false,
    bool CompactTrackTime = true, IdleWidget IdleInfo = IdleWidget.Clock, bool WideIsland = true, bool ScreenshotNotice = true, bool PrivacyDots = true, bool KeyboardNotice = true, bool BatteryNotice = true, bool WidgetWhilePlaying = false, bool NetworkWatch = true, bool SteamWatch = true, bool NvidiaWatch = true, bool PiWatch = true, string PiHost = "", bool SleepyWatch = true,
    string SleepyHost = "", long SleepySeen = 0, bool DropToTray = true, bool UsbNotice = true, bool FocusNotice = true, bool BrowserDownloads = true, bool LyricsExpanded = false)
{
    private static string Root => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Kiyan");
    private static string SettingsFile => Path.Combine(Root, "overlay.json");

    internal static OverlayPreferences Load(string? settingsFile = null)
    {
        string file = settingsFile ?? SettingsFile;
        try
        {
            if (File.Exists(file))
            {
                var value = JsonSerializer.Deserialize<OverlayPreferences>(File.ReadAllText(file));
                if (value is not null)
                    return value with
                    {
                        // Elle düzenlenmiş dosyada "null" gelen dizeler başlangıçta Split/karşılaştırmada çökmesin.
                        Monitor = value.Monitor ?? "",
                        ClipExclusions = value.ClipExclusions ?? "",
                        Language = Enum.IsDefined(value.Language) ? value.Language : UiLanguage.Turkish,
                        Edge =Enum.IsDefined(value.Edge) ? value.Edge : DockEdge.Top,
                        Colors = Enum.IsDefined(value.Colors) ? value.Colors : ColorMode.Dark,
                        Shake = Enum.IsDefined(value.Shake) ? value.Shake : ShakeSensitivity.Off,
                        Accent = Enum.IsDefined(value.Accent) ? value.Accent : AccentChoice.Mint,
                        Shape = Enum.IsDefined(value.Shape) ? value.Shape : TopShape.Capsule,
                        HoverResponse = Enum.IsDefined(value.HoverResponse) ? value.HoverResponse : EdgeResponse.Balanced,
                        Clock = Enum.IsDefined(value.Clock) ? value.Clock : IdleClockStyle.Off,
                        TopOffset = Math.Clamp(value.TopOffset, -100, 100),
                        BottomOffset = Math.Clamp(value.BottomOffset, -100, 100),
                        SideOffset = Math.Clamp(value.SideOffset, -100, 100),
                        Tabs = Enum.IsDefined(value.Tabs) ? value.Tabs : TabAppearance.Icons,
                        Surface = Enum.IsDefined(value.Surface) ? value.Surface : SurfaceStyle.Black,
                        Seek = Enum.IsDefined(value.Seek) ? value.Seek : SeekStyle.Classic,
                        LineThickness = Math.Clamp(value.LineThickness, 2, 8),
                        ClipLimit = Math.Clamp(value.ClipLimit, 5, 50),
                        DeskStyle = Enum.IsDefined(value.DeskStyle) ? value.DeskStyle : DeskClockStyle.Minimal,
                        DeskScale = Math.Clamp(value.DeskScale, 50, 250),
                        Pet = Enum.IsDefined(value.Pet) ? value.Pet : PetKind.None,
                        TaskbarEdge = value.TaskbarEdge is DockEdge.Bottom or DockEdge.Left or DockEdge.Right ? value.TaskbarEdge : DockEdge.Bottom,
                        TaskbarScale = Math.Clamp(value.TaskbarScale, 85, 130),
                        EdgeZone = Math.Clamp(value.EdgeZone, 2, 16),
                        TextScale = Math.Clamp(value.TextScale, 85, 130),
                        LaunchSlots = Math.Clamp(value.LaunchSlots, 1, Shortcuts.Count),
                        ClipRetention = Math.Clamp(value.ClipRetention, 0, 365),
                        DeskInk = Enum.IsDefined(value.DeskInk) ? value.DeskInk : DeskColor.White,
                        IdleInfo = Enum.IsDefined(value.IdleInfo) ? value.IdleInfo : IdleWidget.Clock
                    };
            }
            var old = Path.Combine(Root, "monitor.txt");
            if (settingsFile is null && File.Exists(old)) return new(File.ReadAllText(old).Trim());
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        catch (JsonException) { }
        return new();
    }

    internal void Save(string? settingsFile = null)
    {
        string file = settingsFile ?? SettingsFile;
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var temporary = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(this));
            File.Move(temporary, file, overwrite: true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
}
