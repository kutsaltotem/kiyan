using System;
using Microsoft.Win32;

namespace Kiyan;

/// <summary>İsteğe bağlı Windows oturum açılışı girdisi (yalnızca geçerli kullanıcı).</summary>
internal static class Startup
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Name = "Kiyan";

    internal static bool IsEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(Name) is string value && value.Length > 0;
        }
        catch (Exception error) when (error is UnauthorizedAccessException or System.Security.SecurityException) { return false; }
    }

    internal static bool Apply(bool enable, string? path = null)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey, writable: true);
            if (enable)
            {
                string? exe = path ?? (System.IO.File.Exists(Installer.InstalledExe) ? Installer.InstalledExe : Environment.ProcessPath);
                if (string.IsNullOrEmpty(exe)) return false;
                key.SetValue(Name, $"\"{exe}\"");
            }
            else key.DeleteValue(Name, throwOnMissingValue: false);
            return true;
        }
        catch (Exception error) when (error is UnauthorizedAccessException or System.Security.SecurityException or System.IO.IOException)
        {
            return false;
        }
    }
}
