using System;
using System.IO;
using System.Text.Json;

namespace Kiyan;

internal enum DockEdge { Top, Left, Right, Bottom }
internal enum ColorMode { Dark, Light, Windows }
internal enum IdleClockStyle { Off, Bold, Dots }
internal enum TabAppearance { Labels, Icons, Dots }

internal record OverlayPreferences(string Monitor = "", DockEdge Edge = DockEdge.Top, ColorMode Colors = ColorMode.Dark,
    string?[]? ShortcutPaths = null, bool EdgeTrigger = false, bool CaptureClipboard = false,
    ShakeSensitivity Shake = ShakeSensitivity.Off, AccentChoice Accent = AccentChoice.Mint,
    TopShape Shape = TopShape.Capsule, bool VisibilityHotkey = false,
    bool DoubleClickToExpand = false, EdgeResponse HoverResponse = EdgeResponse.Balanced,
    bool ArtworkAmbience = false, IdleClockStyle Clock = IdleClockStyle.Off, bool ClockWhilePlaying = false,
    int TopOffset = 0, int BottomOffset = 0, bool ThinLine = false, bool DoubleClickThinLine = false,
    TabAppearance Tabs = TabAppearance.Labels)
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
                        Edge = Enum.IsDefined(value.Edge) ? value.Edge : DockEdge.Top,
                        Colors = Enum.IsDefined(value.Colors) ? value.Colors : ColorMode.Dark,
                        Shake = Enum.IsDefined(value.Shake) ? value.Shake : ShakeSensitivity.Off,
                        Accent = Enum.IsDefined(value.Accent) ? value.Accent : AccentChoice.Mint,
                        Shape = Enum.IsDefined(value.Shape) ? value.Shape : TopShape.Capsule,
                        HoverResponse = Enum.IsDefined(value.HoverResponse) ? value.HoverResponse : EdgeResponse.Balanced,
                        Clock = Enum.IsDefined(value.Clock) ? value.Clock : IdleClockStyle.Off,
                        TopOffset = Math.Clamp(value.TopOffset, -100, 100),
                        BottomOffset = Math.Clamp(value.BottomOffset, -100, 100),
                        Tabs = Enum.IsDefined(value.Tabs) ? value.Tabs : TabAppearance.Labels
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
