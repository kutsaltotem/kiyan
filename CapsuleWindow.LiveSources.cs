using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace Kiyan;

/// <summary>Ağ, NVIDIA kayıt ve Steam etkinliklerini izleyip etkinlik altyapısına bağlar.</summary>
public partial class CapsuleWindow
{
    private readonly DispatcherTimer networkTimer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(5) };
    private readonly DispatcherTimer steamTimer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(4) };
    private readonly NetworkWatch network = new();
    private NvidiaCaptureWatch? nvidia;
    private IReadOnlyList<string> steamLibraries = [];
    private readonly Dictionary<string, SteamJob> steamJobs = new();
    private bool networkBusy;
    private bool wasOffline, wasSlow;

    internal NetworkWatch Network => network;

    private readonly DispatcherTimer nvidiaLogTimer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1) };
    private readonly NvidiaLogWatch nvidiaLog = new();
    private long? recordingSince;

    private void InitializeNvidiaLog()
    {
        nvidiaLogTimer.Tick += (_, _) => PollNvidiaLog();
        Loaded += (_, _) => UpdateNvidiaLog();
        Closed += (_, _) => nvidiaLogTimer.Stop();
    }

    private void UpdateNvidiaLog()
    {
        if (IsDemo) return;
        nvidiaLogTimer.IsEnabled = preferences.NvidiaWatch;
        if (!nvidiaLogTimer.IsEnabled)
        {
            nvidiaLog.Reset();
            ShowNvidiaState(false, false);
            return;
        }
        PollNvidiaLog();
    }

    private void PollNvidiaLog()
    {
        var interval = TimeSpan.FromSeconds(File.Exists(NvidiaLogWatch.LogPath) ? 1 : 15);
        if (nvidiaLogTimer.Interval != interval) nvidiaLogTimer.Interval = interval;
        var events = nvidiaLog.Poll();
        foreach (var e in events)
        {
            if (e == NvidiaEvent.RecordStart && !nvidiaLog.Recording) continue;
            ApplyNvidiaEvent(e);
        }
        ShowNvidiaState(nvidiaLog.ReplayActive, nvidiaLog.Recording);
    }

    /// <summary>Kalıcı durum: anlık tekrar açıkken küçük “IR” etkinliği, kayıt sürerken süre sayacı.</summary>
    internal void ShowNvidiaState(bool replay, bool recording, long? now = null)
    {
        if (replay)
        {
            string save = NvidiaLogWatch.Hotkey("DVRHKey") ?? "Alt+F10";
            SetActivity(new("replay", Glyphs.Record, "IR", Loc.T("Anlık tekrar açık") + " · " + save + Loc.T(" ile son anları kaydet"), 8));
        }
        else ClearActivity("replay");
        if (recording)
        {
            long stamp = now ?? Environment.TickCount64;
            recordingSince ??= stamp;
            string elapsed = FormatTime((stamp - recordingSince.Value) / 1000d);
            SetActivity(new("capture", Glyphs.Record, $"● {elapsed}", Loc.T("Kayıt sürüyor") + $" · {elapsed}", 40, ActivityTone.Danger));
        }
        else { recordingSince = default; ClearActivity("capture"); }
    }

    internal void ApplyNvidiaEvent(NvidiaEvent e)
    {
        switch (e)
        {
            case NvidiaEvent.ReplayOn:
                ShowNotice(Glyphs.Record, Loc.T("Anlık tekrar açıldı") + " · " + (NvidiaLogWatch.Hotkey("DVRHKey") ?? "Alt+F10") + Loc.T(" ile kaydet"), milliseconds: 3500);
                break;
            case NvidiaEvent.ReplayOff:
                ShowNotice(Glyphs.Record, Loc.T("Anlık tekrar kapandı"), milliseconds: 2500);
                break;
            case NvidiaEvent.RecordStart:
                recordingSince = Environment.TickCount64;
                ShowNotice(Glyphs.Record, Loc.T("Kayıt başlatılıyor") + " · " + (NvidiaLogWatch.Hotkey("ManualHKey") ?? "Alt+F9") + Loc.T(" ile durdur"), milliseconds: 3000);
                break;
            case NvidiaEvent.ProtectedContent:
                ShowNotice(Glyphs.Record, Loc.T("Kayıt durdu · Korumalı içerik"), milliseconds: 6500);
                break;
            case NvidiaEvent.Interrupted:
                ShowNotice(Glyphs.Record, Loc.T("NVIDIA kaydı kesildi"), milliseconds: 5000);
                break;
            case NvidiaEvent.ReplaySaved:
                ShowNotice(Glyphs.Record, Loc.T("Anlık tekrar kaydediliyor…"), milliseconds: 2500);
                break;
        }
    }

    private readonly DispatcherTimer piTimer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(60) };
    private readonly DispatcherTimer sleepyTimer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMinutes(30) };
    private HashSet<string>? piBaseline;
    private int piMisses;
    private string piProblems = "";

    internal string? PiHost => preferences.PiHost is { Length: > 0 } chosen ? chosen
        : Ssh.Hosts() is var hosts && hosts.Contains("super-pi-nb") ? "super-pi-nb" : hosts.FirstOrDefault(host => host == "super-pi");
    internal string? SleepyHost => preferences.SleepyHost is { Length: > 0 } chosen ? chosen
        : Ssh.Hosts().FirstOrDefault(host => host == "mac-mini");

    // Aynı sunucu kapatılıp tekrar seçilse bile eski yanıt geçersiz kalır.
    internal sealed class WatchTarget(string host)
    {
        internal string Host { get; } = host;
        internal bool Busy { get; set; }

        internal static bool Change(ref WatchTarget? current, string? next)
        {
            if (current?.Host == next) return false;
            current = next is null ? null : new WatchTarget(next);
            return true;
        }
    }

    private WatchTarget? piTarget, sleepyTarget;
    private Action? sleepyAction;

    private void InitializeRemoteSources()
    {
        piTimer.Tick += async (_, _) => await SamplePiAsync();
        sleepyTimer.Tick += async (_, _) => await CheckSleepyAsync();
        Loaded += (_, _) =>
        {
            UpdateRemoteSources();
            // Açılıştan kısa süre sonra bir kez bak; sonra periyodik.
            if (!IsDemo) Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(async () =>
            {
                await Task.Delay(15000);
                if (piTimer.IsEnabled) await SamplePiAsync();
                if (sleepyTimer.IsEnabled) await CheckSleepyAsync();
            }));
        };
        Closed += (_, _) =>
        {
            piTimer.Stop();
            sleepyTimer.Stop();
            sleepyExpiry.Stop();
            piTarget = sleepyTarget = null;
        };
    }

    private void UpdateRemoteSources()
    {
        if (IsDemo) return;
        if (WatchTarget.Change(ref piTarget, preferences.PiWatch ? PiHost : null))
        {
            piBaseline = null;
            piMisses = 0;
            piProblems = "";
            ClearActivity("pi");
        }
        piTimer.IsEnabled = piTarget is not null;
        if (WatchTarget.Change(ref sleepyTarget, preferences.SleepyWatch ? SleepyHost : null))
        {
            sleepyExpiry.Stop();
            sleepyExpiry.Tick -= sleepyExpiryHandler;
            sleepyExpiryHandler = null;
            sleepyNotified = 0;
            if (sleepyAction is not null && noticeAction == sleepyAction) ClearNotice();
            sleepyAction = null;
            ClearActivity("sleepy");
        }
        sleepyTimer.IsEnabled = sleepyTarget is not null;
    }

    private async Task SamplePiAsync()
    {
        if (piTarget is not { Busy: false } target) return;
        string host = target.Host;
        target.Busy = true;
        try
        {
            string? output = await Ssh.RunAsync(host, PiHealth.Command);
            if (target != piTarget || closing) return;
            if (output is null)
            {
                if (++piMisses >= 3)
                    SetActivity(new("pi", Glyphs.Server, "Pi ?", Loc.T("Raspberry Pi'ye ulaşılamıyor") + $" ({host})", 20, ActivityTone.Warning));
                return;
            }
            piMisses = 0;
            piBaseline ??= PiHealth.RunningNames(output);
            ApplyPiReport(PiHealth.Parse(output, piBaseline));
            piBaseline.UnionWith(PiHealth.RunningNames(output));
        }
        finally { target.Busy = false; }
    }

    internal void ApplyPiReport(ServiceReport report)
    {
        string problems = string.Join("\n", report.Problems);
        if (report.Problems.Count == 0) ClearActivity("pi");
        else SetActivity(new("pi", Glyphs.Server, $"Pi {report.Problems.Count}",
            Loc.T("Raspberry Pi") + $" · {report.Problems.Count} " + Loc.T("sorun") + "\n" + problems, 35, ActivityTone.Danger));
        if (report.Problems.Count > 0 && problems != piProblems)
            ShowNotice(Glyphs.Server, Loc.T("Raspberry Pi") + " · " + report.Problems[0], milliseconds: 4500);
        else if (report.Problems.Count == 0 && piProblems.Length > 0)
            ShowNotice(Glyphs.Server, Loc.T("Raspberry Pi servisleri yeniden sağlıklı"), milliseconds: 3000);
        piProblems = problems;
    }

    private long sleepyNotified;
    private DateTime sleepyNotifiedAt;
    private static readonly TimeSpan SleepyChipLife = TimeSpan.FromMinutes(30);
    private readonly DispatcherTimer sleepyExpiry = new(DispatcherPriority.Background) { Interval = SleepyChipLife };
    private EventHandler? sleepyExpiryHandler;

    /// <summary>Etiket süresi doldu: raporu görülmüş say, kapsülden kaldır.</summary>
    private void ExpireSleepy(long modified)
    {
        ClearActivity("sleepy");
        if (modified > preferences.SleepySeen) SetPreferences(preferences with { SleepySeen = modified });
    }

    private async Task CheckSleepyAsync()
    {
        if (sleepyTarget is not { Busy: false } target) return;
        target.Busy = true;
        try
        {
            var report = await SleepyTokenReport.ReadAsync(target.Host);
            if (target != sleepyTarget || closing) return;
            if (report is null || report.Modified <= preferences.SleepySeen) return;
            // Bakılmamış rapor yarım saatten uzun beklerse görülmüş sayılır: etiket kapsülde süresiz takılı kalmaz.
            if (sleepyNotified == report.Modified && DateTime.Now - sleepyNotifiedAt >= SleepyChipLife) { ExpireSleepy(report.Modified); return; }
            string summary = SleepyTokenReport.Summary(report.Text);
            void OpenCurrent()
            {
                if (!closing && target == sleepyTarget && report.Modified == sleepyNotified
                    && report.Modified > preferences.SleepySeen) OpenSleepyReport(report);
            }
            SetActivity(new("sleepy", Glyphs.Moon, "sleepy", "sleepytoken · " + summary + " · " + Loc.T("tıkla: aç"), 5,
                Click: OpenCurrent));
            // Bildirim her rapor için bir kez; yarım saatlik her denetimde yeniden çıkmaz.
            if (sleepyNotified != report.Modified)
            {
                sleepyNotified = report.Modified;
                sleepyNotifiedAt = DateTime.Now;
                long modified = report.Modified;
                sleepyExpiry.Stop();
                sleepyExpiry.Tick -= sleepyExpiryHandler;
                sleepyExpiryHandler = (_, _) => { sleepyExpiry.Stop(); if (!closing && target == sleepyTarget && sleepyNotified == modified) ExpireSleepy(modified); };
                sleepyExpiry.Tick += sleepyExpiryHandler;
                sleepyExpiry.Start();
                sleepyAction = OpenCurrent;
                ShowNotice(Glyphs.Moon, Loc.T("sleepytoken raporu hazır · tıkla: aç"), milliseconds: 6000, onClick: OpenCurrent);
            }
        }
        finally { target.Busy = false; }
    }

    private void OpenSleepyReport(SleepyReport report)
    {
        try
        {
            string file = Path.Combine(Path.GetTempPath(), "kiyan-sleepytoken-raporu.md");
            File.WriteAllText(file, $"<!-- {report.Path} -->\n" + report.Text);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("notepad.exe", $"\"{file}\"") { UseShellExecute = false });
        }
        catch (Exception error) when (error is IOException or System.ComponentModel.Win32Exception or UnauthorizedAccessException)
        {
            AppLog.Error("sleepytoken raporu açılamadı", error);
            return;
        }
        sleepyExpiry.Stop();
        ClearActivity("sleepy");
        SetPreferences(preferences with { SleepySeen = report.Modified });
        Expand(false);
    }

    private void InitializeLiveSources()
    {
        networkTimer.Tick += async (_, _) => await SampleNetworkAsync();
        steamTimer.Tick += (_, _) => SampleSteam();
        Loaded += (_, _) => UpdateLiveSources();
        Closed += (_, _) => { networkTimer.Stop(); network.Reset(); steamTimer.Stop(); nvidia?.Dispose(); };
    }

    private void UpdateLiveSources()
    {
        if (IsDemo) return;
        networkTimer.IsEnabled = preferences.NetworkWatch;
        if (!preferences.NetworkWatch) { network.Reset(); ClearActivity("network"); wasOffline = wasSlow = false; }
        if (preferences.SteamWatch && steamLibraries.Count == 0) steamLibraries = SteamWatch.Libraries();
        steamTimer.IsEnabled = preferences.SteamWatch && steamLibraries.Count > 0;
        if (!steamTimer.IsEnabled) foreach (var id in steamJobs.Keys.ToList()) { ClearActivity("steam:" + id); steamJobs.Remove(id); }
        if (preferences.NvidiaWatch && nvidia is null && NvidiaCaptureWatch.CaptureFolder() is { } folder)
        {
            nvidia = new NvidiaCaptureWatch(folder);
            nvidia.Created += path => Dispatcher.BeginInvoke(new Action(async () => await TrackCaptureAsync(path)));
        }
        else if (!preferences.NvidiaWatch && nvidia is not null) { nvidia.Dispose(); nvidia = null; }
    }

    private async Task SampleNetworkAsync()
    {
        if (networkBusy || !networkTimer.IsEnabled) return;
        networkBusy = true;
        try { if (!await network.SampleAsync() || !networkTimer.IsEnabled) return; }
        catch (Exception error) when (error is InvalidOperationException or NetworkInformationException) { return; }
        finally { networkBusy = false; }
        ApplyNetwork(network.InternetOk, network.RecentLatency);
    }

    /// <summary>Öz test de doğrudan çağırır.</summary>
    internal void ApplyNetwork(bool internetOk, long? latency)
    {
        bool offline = !internetOk;
        bool slow = !offline && latency is > 150;
        if (offline)
            SetActivity(new("network", Glyphs.Network, Loc.T("Bağlantı yok"), Loc.T("İnternet bağlantısı yok"), 50, ActivityTone.Danger));
        else if (slow)
            SetActivity(new("network", Glyphs.Network, $"{latency} ms",
                Loc.T("Ağ gecikmesi yüksek") + $" · {latency} ms" + (network.Gateway is { } g ? $" ({g})" : ""), 30, ActivityTone.Warning));
        else ClearActivity("network");
        if (offline && !wasOffline) ShowNotice(Glyphs.Network, Loc.T("İnternet bağlantısı kesildi"), milliseconds: 3500);
        else if (!offline && wasOffline) ShowNotice(Glyphs.Network, Loc.T("İnternet geri geldi"), milliseconds: 2500);
        else if (slow && !wasSlow) ShowNotice(Glyphs.Network, Loc.T("Ağ gecikmesi yüksek") + $" · {latency} ms", milliseconds: 3000);
        wasOffline = offline;
        wasSlow = slow;
    }

    private void SampleSteam()
    {
        var (current, installed) = SteamWatch.Scan(steamLibraries);
        foreach (var finished in steamJobs.Keys.Except(current.Keys).ToList())
        {
            var job = steamJobs[finished];
            steamJobs.Remove(finished);
            ClearActivity("steam:" + finished);
            if (!installed.Contains(finished)) continue;
            ShowNotice(Glyphs.Download, (job.Updating ? Loc.T("Güncelleme bitti") : Loc.T("İndirme bitti")) + " · " + job.Name, milliseconds: 4000);
        }
        foreach (var job in current.Values) ApplySteamJob(SteamLive.Adjust(job));
    }

    internal void ApplySteamJob(SteamJob job)
    {
        steamJobs[job.AppId] = job;
        string name = job.Name.Length > 16 ? job.Name[..16] + "…" : job.Name;
        SetActivity(new("steam:" + job.AppId, Glyphs.Download, $"%{job.Percent}",
            (job.Updating ? Loc.T("Steam güncelliyor") : Loc.T("Steam indiriyor")) + $" · {name} · %{job.Percent}"
            + (job.Total > 0 ? $" ({job.Done / 1048576d / 1024:0.0}/{job.Total / 1048576d / 1024:0.0} GB)" : ""), 10));
    }

    /// <summary>
    /// Yeni NVIDIA dosyası: yazma bitip boyut sabitlenince “kaydedildi” bildirimi. Kayıt sürüyor durumu artık
    /// NVIDIA günlüğünden (CaptureCore.log) gelir.
    /// </summary>
    internal async Task TrackCaptureAsync(string path)
    {
        bool replay = NvidiaCaptureWatch.IsReplay(path);
        string game = NvidiaCaptureWatch.GameOf(path);
        long last = -1;
        for (int i = 0; i < 7200; i++)
        {
            long size;
            try { size = new FileInfo(path).Length; }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { size = last; }
            if (size == last && i > 2) break;
            last = size;
            await Task.Delay(1500);
        }
        if (!File.Exists(path) || last <= 0) return;
        string folder = Path.GetDirectoryName(path)!;
        ShowNotice(replay ? Glyphs.Record : Glyphs.Record,
            (replay ? Loc.T("Anlık tekrar kaydedildi") : Loc.T("Kayıt kaydedildi")) + (game.Length > 0 ? " · " + game : "") + Loc.T(" · tıkla: klasörü aç"),
            milliseconds: 4500, onClick: () =>
            {
                try { System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{path}\""); }
                catch (Exception error) when (error is System.ComponentModel.Win32Exception or InvalidOperationException) { AppLog.Error("Klasör açılamadı: " + folder, error); }
                Expand(false);
            });
    }
}
