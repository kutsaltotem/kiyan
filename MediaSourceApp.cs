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

    private static void Release(object? item)
    {
        if (item is not null && Marshal.IsComObject(item)) Marshal.ReleaseComObject(item);
    }
}
