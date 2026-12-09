using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Kiyan;

/// <summary>Kullanıcının kendi SSH yapılandırmasıyla (anahtar, ~/.ssh/config) salt okunur uzak komut çalıştırır.</summary>
internal static class Ssh
{
    internal static string ConfigPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".ssh", "config");

    /// <summary>~/.ssh/config içindeki takma adlar (ör. super-pi-nb, mac-mini).</summary>
    internal static IReadOnlyList<string> Hosts()
    {
        try
        {
            if (!File.Exists(ConfigPath)) return [];
            return File.ReadAllLines(ConfigPath)
                .Select(line => Regex.Match(line, @"^\s*Host\s+(.+)$", RegexOptions.IgnoreCase))
                .Where(match => match.Success)
                .SelectMany(match => match.Groups[1].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                .Where(host => !host.Contains('*')).ToList();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return []; }
    }

    internal static async Task<string?> RunAsync(string host, string command, int timeoutSeconds = 15)
    {
        var start = new ProcessStartInfo("ssh.exe")
        {
            RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true,
            StandardOutputEncoding = System.Text.Encoding.UTF8
        };
        foreach (var argument in new[] { "-o", "BatchMode=yes", "-o", $"ConnectTimeout={Math.Min(8, timeoutSeconds)}", host, command })
            start.ArgumentList.Add(argument);
        try
        {
            using var process = Process.Start(start);
            if (process is null) return null;
            var output = process.StandardOutput.ReadToEndAsync();
            var finished = process.WaitForExitAsync();
            if (await Task.WhenAny(finished, Task.Delay(TimeSpan.FromSeconds(timeoutSeconds))) != finished)
            {
                try { process.Kill(); } catch (InvalidOperationException) { }
                return null;
            }
            return process.ExitCode == 0 ? await output : null;
        }
        catch (Exception error) when (error is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            AppLog.Error("ssh çalıştırılamadı", error);
            return null;
        }
    }
}

internal sealed record ServiceReport(bool Reachable, IReadOnlyList<string> Problems, int Running, int FailedUnits);

/// <summary>Raspberry Pi servis sağlığı: Docker konteynerleri ve başarısız systemd birimleri.</summary>
internal static class PiHealth
{
    internal const string Command =
        "docker ps -a --format '{{.Names}}|{{.Status}}'; " +
        "for u in $(systemctl --failed --no-legend --plain | awk '{print $1}'); do " +
        "echo \"UNIT|$u|$(systemctl show -p Description --value $u)|$(systemctl show -p ExecMainStatus --value $u)\"; done; " +
        "echo \"FAILED:$(systemctl --failed --no-legend --plain | wc -l)\"";

    internal static async Task<ServiceReport> ReadAsync(string host, IReadOnlySet<string> knownRunning)
    {
        string? output = await Ssh.RunAsync(host, Command);
        return output is null ? new(false, [], 0, 0) : Parse(output, knownRunning);
    }

    /// <summary>Daha önce çalışan konteyner durduysa ya da sağlıksızsa sorun sayılır; zaten durdurulmuş eskiler sayılmaz.</summary>
    internal static ServiceReport Parse(string output, IReadOnlySet<string> knownRunning)
    {
        var problems = new List<string>();
        var units = new List<string>();
        int running = 0, failed = 0;
        foreach (var raw in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            string line = raw.Trim();
            if (line.StartsWith("FAILED:", StringComparison.Ordinal)) { int.TryParse(line[7..], out failed); continue; }
            if (line.StartsWith("UNIT|", StringComparison.Ordinal))
            {
                // Başarısız systemd birimi: adı, açıklaması ve çıkış kodu (ör. acilis-radari · Açılış Radarı veri hattı · çıkış 3)
                var unit = line.Split('|');
                string name0 = unit.Length > 1 ? unit[1].Replace(".service", "") : "?";
                string description = unit.Length > 2 && unit[2].Length > 0 ? " · " + unit[2] : "";
                string code = unit.Length > 3 && unit[3].Length > 0 && unit[3] != "0" ? " · çıkış " + unit[3] : "";
                units.Add(name0 + description + code);
                continue;
            }
            var parts = line.Split('|', 2);
            if (parts.Length != 2) continue;
            string name = parts[0], status = parts[1];
            bool up = status.StartsWith("Up", StringComparison.Ordinal);
            if (up) running++;
            if (status.Contains("(unhealthy)", StringComparison.Ordinal)) problems.Add(name + " · sağlıksız");
            else if (status.StartsWith("Restarting", StringComparison.Ordinal)) problems.Add(name + " · yeniden başlıyor");
            else if (!up && knownRunning.Contains(name)) problems.Add(name + " · durdu");
        }
        if (units.Count > 0) problems.AddRange(units);
        else if (failed > 0) problems.Add($"systemd · {failed} başarısız birim");
        return new(true, problems, running, failed);
    }

    internal static HashSet<string> RunningNames(string output) => output.Split('\n', StringSplitOptions.RemoveEmptyEntries)
        .Select(line => line.Trim().Split('|', 2)).Where(parts => parts.Length == 2 && parts[1].StartsWith("Up", StringComparison.Ordinal))
        .Select(parts => parts[0]).ToHashSet();
}

internal sealed record SleepyReport(long Modified, string Path, string Text);

/// <summary>Mac mini'deki sleepytoken gece raporunun en yenisi (yalnız okunur).</summary>
internal static class SleepyTokenReport
{
    // Kalıp (glob) yerine find: macOS'un varsayılan kabuğu zsh, eşleşmeyen kalıpta komutu tümden iptal ediyor.
    internal const string Command =
        "f=$(find ~/sleepytoken ~/sleepytoken-inputs -maxdepth 5 -name REPORT.md -type f 2>/dev/null " +
        "| xargs -I{} stat -f \"%m {}\" {} 2>/dev/null | sort -rn | head -1 | cut -d\" \" -f2-); " +
        "[ -n \"$f\" ] && { stat -f %m \"$f\"; echo \"$f\"; head -c 6000 \"$f\"; }";

    internal static async Task<SleepyReport?> ReadAsync(string host)
    {
        string? output = await Ssh.RunAsync(host, Command, 20);
        if (string.IsNullOrWhiteSpace(output)) return null;
        var lines = output.Split('\n');
        return lines.Length >= 2 && long.TryParse(lines[0].Trim(), out long modified)
            ? new(modified, lines[1].Trim(), string.Join('\n', lines.Skip(2)).Trim()) : null;
    }

    /// <summary>Kapsül için tek satır özet: ilk anlamlı başlık ya da satır.</summary>
    internal static string Summary(string text) =>
        text.Split('\n').Select(line => line.Trim().TrimStart('#', ' ', '*', '-')).FirstOrDefault(line => line.Length > 3) ?? "sleepytoken";
}
