using System;
using System.IO;
using System.Text.Json;

namespace Kiyan;

internal enum DockEdge { Top, Left, Right }
internal enum ColorMode { Dark, Light }

internal record OverlayPreferences(string Monitor = "", DockEdge Edge = DockEdge.Top, ColorMode Colors = ColorMode.Dark)
{
    private static string Root => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Kiyan");
    private static string SettingsFile => Path.Combine(Root, "overlay.json");

    internal static OverlayPreferences Load()
    {
        try
        {
            if (File.Exists(SettingsFile))
            {
                var value = JsonSerializer.Deserialize<OverlayPreferences>(File.ReadAllText(SettingsFile));
                if (value is not null)
                    return value with
                    {
                        Edge = Enum.IsDefined(value.Edge) ? value.Edge : DockEdge.Top,
                        Colors = Enum.IsDefined(value.Colors) ? value.Colors : ColorMode.Dark
                    };
            }
            var old = Path.Combine(Root, "monitor.txt");
            if (File.Exists(old)) return new(File.ReadAllText(old).Trim());
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        catch (JsonException) { }
        return new();
    }

    internal void Save()
    {
        Directory.CreateDirectory(Root);
        var temporary = SettingsFile + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(this));
            File.Move(temporary, SettingsFile, overwrite: true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
}
