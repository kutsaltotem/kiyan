using System;
using System.Runtime.InteropServices;

namespace Kiyan;

internal static class MediaSourceApp
{
    internal static bool UseInstalledSource(string? appId, bool open)
    {
        if (string.IsNullOrWhiteSpace(appId)) return false;
        var type = Type.GetTypeFromProgID("Shell.Application", throwOnError: true)!;
        dynamic? shell = null;
        dynamic? folder = null;
        dynamic? items = null;
        try
        {
            shell = Activator.CreateInstance(type);
            folder = shell?.NameSpace("shell:AppsFolder");
            items = folder?.Items();
            if (items is null) return false;
            int count = items.Count;
            for (int index = 0; index < count; index++)
            {
                dynamic? item = items.Item(index);
                try
                {
                    if (item is null || !string.Equals((string)item.Path, appId, StringComparison.OrdinalIgnoreCase)) continue;
                    if (open) item.InvokeVerb();
                    return true;
                }
                finally { Release(item); }
            }
            return false;
        }
        finally
        {
            Release(items);
            Release(folder);
            Release(shell);
        }
    }

    internal static string ShortName(string? appId)
    {
        if (string.IsNullOrWhiteSpace(appId)) return "";
        string id = appId.Trim();
        string lower = id.ToLowerInvariant();
        if (lower.Contains("msedge")) return "Edge";
        if (lower.Contains("chrome")) return "Chrome";
        if (lower.Contains("firefox")) return "Firefox";
        if (lower.Contains("spotify")) return "Spotify";
        if (lower.Contains("zunemusic") || lower.Contains("mediaplayer")) return "Medya Oynatıcı";
        if (lower.Contains("applemusic") || lower.Contains("itunes")) return "Apple Music";
        if (lower.Contains("vlc")) return "VLC";
        if (lower.Contains("discord")) return "Discord";
        if (lower.Contains("jellyfin")) return "Jellyfin";
        string name = id;
        int bang = name.IndexOf('!');
        if (bang > 0) name = name[..bang];
        int underscore = name.IndexOf('_');
        if (underscore > 0) name = name[..underscore];
        name = System.IO.Path.GetFileNameWithoutExtension(name.Replace('\\', '/').Split('/')[^1]);
        int dot = name.LastIndexOf('.');
        if (dot >= 0 && dot < name.Length - 1) name = name[(dot + 1)..];
        return name.Length > 14 ? name[..14] : name;
    }

    private static void Release(object? item)
    {
        if (item is not null && Marshal.IsComObject(item)) Marshal.ReleaseComObject(item);
    }
}
