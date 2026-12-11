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
    private DateTime recordingSince;

    private void InitializeNvidiaLog()
    {
        nvidiaLogTimer.Tick += (_, _) => PollNvidiaLog();
        Loaded += (_, _) => UpdateNvidiaLog();
        Closed += (_, _) => nvidiaLogTimer.Stop();
    }

    private void UpdateNvidiaLog()
    {
        if (IsDemo) return;
        nvidiaLogTimer.IsEnabled = preferences.NvidiaWatch && File.Exists(NvidiaLogWatch.LogPath);
        if (!nvidiaLogTimer.IsEnabled) { ClearActivity("replay"); ClearActivity("capture"); return; }
        PollNvidiaLog();
    }

    private void PollNvidiaLog()
    {
        var events = nvidiaLog.Poll();
        foreach (var e in events)
        {
            if (e == NvidiaEvent.RecordStart && !nvidiaLog.Recording) continue;
            ApplyNvidiaEvent(e);
        }
        ShowNvidiaState(nvidiaLog.ReplayActive, nvidiaLog.Recording);
    }

    /// <summary>Kalıcı durum: anlık tekrar açıkken küçük “IR” etkinliği, kayıt sürerken süre sayacı.</summary>
    internal void ShowNvidiaState(bool replay, bool recording)
    {
        if (replay)
        {
            string save = NvidiaLogWatch.Hotkey("DVRHKey") ?? "Alt+F10";
            SetActivity(new("replay", Glyphs.Record, "IR", Loc.T("Anlık tekrar açık") + " · " + save + Loc.T(" ile son anları kaydet"), 8));
        }
        else ClearActivity("replay");
        if (recording)
        {
            if (recordingSince == default) recordingSince = DateTime.Now;
            var elapsed = DateTime.Now - recordingSince;
            SetActivity(new("capture", Glyphs.Record, $"● {elapsed:m\\:ss}", Loc.T("Kayıt sürüyor") + $" · {elapsed:m\\:ss}", 40, ActivityTone.Danger));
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
                recordingSince = DateTime.Now;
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
        Closed += (_, _) => { piTimer.Stop(); sleepyTimer.Stop(); };
    }

    private void UpdateRemoteSources()
    {
        if (IsDemo) return;
        piTimer.IsEnabled = preferences.PiWatch && PiHost is not null;
        if (!piTimer.IsEnabled) ClearActivity("pi");
        sleepyTimer.IsEnabled = preferences.SleepyWatch && SleepyHost is not null;
        if (!sleepyTimer.IsEnabled) ClearActivity("sleepy");
    }

    private bool piBusy;

    private async Task SamplePiAsync()
    {
        if (piBusy || PiHost is not { } host) return;
        piBusy = true;
        try
        {
            string? output = await Ssh.RunAsync(host, PiHealth.Command);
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
        finally { piBusy = false; }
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

    private bool sleepyBusy;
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
        if (sleepyBusy || SleepyHost is not { } host) return;
        sleepyBusy = true;
        try
        {
            var report = await SleepyTokenReport.ReadAsync(host);
            if (report is null || report.Modified <= preferences.SleepySeen) return;
            // Bakılmamış rapor yarım saatten uzun beklerse görülmüş sayılır: etiket kapsülde süresiz takılı kalmaz.
            if (sleepyNotified == report.Modified && DateTime.Now - sleepyNotifiedAt >= SleepyChipLife) { ExpireSleepy(report.Modified); return; }
            string summary = SleepyTokenReport.Summary(report.Text);
            SetActivity(new("sleepy", Glyphs.Moon, "sleepy", "sleepytoken · " + summary + " · " + Loc.T("tıkla: aç"), 5,
                Click: () => OpenSleepyReport(report)));
            // Bildirim her rapor için bir kez; yarım saatlik her denetimde yeniden çıkmaz.
            if (sleepyNotified != report.Modified)
            {
                sleepyNotified = report.Modified;
                sleepyNotifiedAt = DateTime.Now;
                long modified = report.Modified;
                sleepyExpiry.Stop();
                sleepyExpiry.Tick -= sleepyExpiryHandler;
                sleepyExpiryHandler = (_, _) => { sleepyExpiry.Stop(); if (sleepyNotified == modified) ExpireSleepy(modified); };
                sleepyExpiry.Tick += sleepyExpiryHandler;
                sleepyExpiry.Start();
                ShowNotice(Glyphs.Moon, Loc.T("sleepytoken raporu hazır · tıkla: aç"), milliseconds: 6000, onClick: () => OpenSleepyReport(report));
            }
        }
        finally { sleepyBusy = false; }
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
        }
        ClearActivity("sleepy");
        SetPreferences(preferences with { SleepySeen = report.Modified });
        Expand(false);
    }

    private void InitializeLiveSources()
    {
        networkTimer.Tick += async (_, _) => await SampleNetworkAsync();
        steamTimer.Tick += (_, _) => SampleSteam();
        Loaded += (_, _) => UpdateLiveSources();
        Closed += (_, _) => { networkTimer.Stop(); steamTimer.Stop(); nvidia?.Dispose(); };
    }

    private void UpdateLiveSources()
    {
        if (IsDemo) return;
        networkTimer.IsEnabled = preferences.NetworkWatch;
        if (!preferences.NetworkWatch) { ClearActivity("network"); wasOffline = wasSlow = false; }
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
        if (networkBusy) return;
        networkBusy = true;
        try { await network.SampleAsync(); }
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
        var current = SteamWatch.ActiveJobs(steamLibraries).ToDictionary(job => job.AppId);
        foreach (var finished in steamJobs.Keys.Except(current.Keys).ToList())
        {
            var job = steamJobs[finished];
            steamJobs.Remove(finished);
            ClearActivity("steam:" + finished);
            ShowNotice(Glyphs.Download, (job.Updating ? Loc.T("Güncelleme bitti") : Loc.T("İndirme bitti")) + " · " + job.Name, milliseconds: 4000);
        }
        foreach (var job in current.Values) ApplySteamJob(job);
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
