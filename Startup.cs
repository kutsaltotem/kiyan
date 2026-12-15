using System;
using Microsoft.Win32;

namespace Kiyan;

/// <summary>İsteğe bağlı Windows oturum açılışı girdisi (yalnızca geçerli kullanıcı).</summary>
internal static class Startup
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Name = "Kiyan";

    /// <summary>Oturum açıldıktan sonra başlangıç uygulamalarının geldiği süre (yüklü bilgisayarda 94 sn ölçüldü).</summary>
    internal static readonly TimeSpan LogonWindow = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Oturum yeni mi açıldı. Kiyan hem ayarından hem Başlangıç klasöründen kayıtlıysa ikinci kopya bu sırada gelir:
    /// kullanıcı simgeye tıklamış değildir, ayarlar penceresi açılmamalı.
    /// </summary>
    internal static bool DuringLogon()
    {
        DateTime? shell = null;
        int session = System.Diagnostics.Process.GetCurrentProcess().SessionId;
        foreach (var process in System.Diagnostics.Process.GetProcessesByName("explorer"))
            using (process)
            {
                try
                {
                    if (process.SessionId == session && (shell is null || process.StartTime < shell)) shell = process.StartTime;
                }
                catch (Exception error) when (error is InvalidOperationException or System.ComponentModel.Win32Exception) { }
            }
        return WithinLogon(shell, DateTime.Now);
    }

    internal static bool WithinLogon(DateTime? shellStart, DateTime now) =>
        shellStart is { } start && now - start is var age && age >= TimeSpan.Zero && age < LogonWindow;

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
