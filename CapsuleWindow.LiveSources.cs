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

    /// <summary>Yeni NVIDIA dosyası: boyutu büyümeye devam ederse kayıt sürüyor, durunca kaydedildi bildirimi.</summary>
    internal async Task TrackCaptureAsync(string path)
    {
        bool replay = NvidiaCaptureWatch.IsReplay(path);
        string game = NvidiaCaptureWatch.GameOf(path);
        long last = -1;
        var started = DateTime.Now;
        for (int i = 0; i < 7200; i++)
        {
            long size;
            try { size = new FileInfo(path).Length; }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { size = last; }
            if (size == last && i > 2) break;
            if (i >= 3 && !replay)
                SetActivity(new("capture", Glyphs.Record, $"● {DateTime.Now - started:m\\:ss}", Loc.T("Kayıt sürüyor") + " · " + game, 40, ActivityTone.Danger));
            last = size;
            await Task.Delay(1500);
        }
        ClearActivity("capture");
        if (!File.Exists(path)) return;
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
