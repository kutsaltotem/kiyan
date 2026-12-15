using System;
using System.Windows;
using System.Windows.Threading;

namespace Kiyan;

public partial class App : Application
{
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
#if KIYAN_PREVIEW
        // Önizleme paketinde çift tıklama, kurulu kopyaya sinyal göndermeden demo açar.
        bool selfTest = e.Args is ["--self-test", _];
        if (!selfTest && e.Args.Length != 0 && e.Args is not ["--demo"] and not ["--demo-empty"])
        {
            Shutdown(2);
            return;
        }
#endif
        if (e.Args.Length == 2 && e.Args[0] == "--self-test")
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            Shutdown(await SelfTest.RunAsync(e.Args[1]));
            return;
        }

        if (e.Args.Length == 2 && e.Args[0] == "--radar-capture")
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            System.IO.File.WriteAllBytes(e.Args[1], await MusicRadar.CaptureAsync(3));
            Shutdown(0);
            return;
        }

        if (e.Args.Length is 2 or 3 && e.Args[0] == "--radar-live")
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            NAudio.Wave.MediaFoundationReader? reader = null;
            NAudio.Wave.WasapiOut? output = null;
            if (e.Args.Length == 3)
            {
                reader = new NAudio.Wave.MediaFoundationReader(e.Args[2]);
                output = new NAudio.Wave.WasapiOut();
                output.Init(reader);
                output.Volume = .5f;
                output.Play();
                await System.Threading.Tasks.Task.Delay(500);
            }
            var sample = await MusicRadar.CaptureAsync();
            output?.Stop();
            output?.Dispose();
            reader?.Dispose();
            var live = MusicRadar.HasAudio(sample)
                ? await MusicRadar.RecognizeAsync(sample, MusicRadar.LoadToken())
                : new RadarResult(false, "sessiz");
            System.IO.File.WriteAllText(e.Args[1], $"{live.Found}|{live.Artist}|{live.Title}|{live.Message}|{sample.Length}");
            Shutdown(0);
            return;
        }

        if (e.Args.Length == 3 && e.Args[0] == "--bt-battery")
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            int? level = await BluetoothBattery.ForAsync(e.Args[1]);
            System.IO.File.WriteAllText(e.Args[2], level?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "yok");
            Shutdown(0);
            return;
        }

        if (e.Args.Length == 3 && e.Args[0] == "--clip-seed")
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            int days = int.Parse(e.Args[1], System.Globalization.CultureInfo.InvariantCulture);
            var seeded = new ClipboardShelf(ClipboardShelf.LocalPath) { Clock = () => DateTimeOffset.Now.AddDays(-days), MaxItems = 50 };
            seeded.Reload();
            seeded.Add(ClipEntry.FromText(e.Args[2])!);
            Shutdown(0);
            return;
        }

        if (e.Args.Length == 5 && e.Args[0] == "--lyrics-test")
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            var lines = await new Lyrics().FindAsync(LyricKey.From(e.Args[1], e.Args[2], double.Parse(e.Args[3], System.Globalization.CultureInfo.InvariantCulture)),
                System.Threading.CancellationToken.None) ?? [];
            System.IO.File.WriteAllText(e.Args[4], $"{lines.Count}|{Lyrics.At(lines, 30)}");
            Shutdown(0);
            return;
        }

        if (e.Args.Length == 3 && e.Args[0] == "--radar-file")
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            var result = await MusicRadar.RecognizeAsync(System.IO.File.ReadAllBytes(e.Args[1]), MusicRadar.LoadToken(),
                fileName: System.IO.Path.GetFileName(e.Args[1]));
            System.IO.File.WriteAllText(e.Args[2], $"{result.Found}|{result.Artist}|{result.Title}|{result.Message}");
            Shutdown(0);
            return;
        }

        if (e.Args.Length == 2 && e.Args[0] == "--remote-check")
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            var lines = new System.Collections.Generic.List<string> { "ssh takma adları: " + string.Join(", ", Ssh.Hosts()) };
            var sleepy = await SleepyTokenReport.ReadAsync("mac-mini");
            lines.Add(sleepy is null ? "sleepytoken: okunamadı" : $"sleepytoken: {sleepy.Modified} · {sleepy.Path} · {SleepyTokenReport.Summary(sleepy.Text)}");
            var pi = await PiHealth.ReadAsync("super-pi-nb", new System.Collections.Generic.HashSet<string>());
            lines.Add($"pi: erişim {pi.Reachable} · çalışan {pi.Running} · sorun {string.Join(" | ", pi.Problems)}");
            var nv = new NvidiaLogWatch();
            nv.Poll();
            lines.Add($"nvidia: kaydet {NvidiaLogWatch.Hotkey("DVRHKey")} · aç/kapa {NvidiaLogWatch.Hotkey("IRToggleHKey")} · kayıt {NvidiaLogWatch.Hotkey("ManualHKey")} · anlık tekrar açık {nv.ReplayActive} · kayıt sürüyor {nv.Recording}");
            System.IO.File.WriteAllLines(e.Args[1], lines);
            Shutdown(0);
            return;
        }

        if (e.Args.Length == 2 && e.Args[0] == "--audio-list")
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            var lines = new System.Collections.Generic.List<string>();
            foreach (var output in AudioDevices.Outputs()) lines.Add($"çıkış|{output.Name}|{(output.IsDefault ? "varsayılan" : "")}");
            foreach (var session in AudioDevices.Sessions()) lines.Add($"oturum|{session.Name}|%{session.Level * 100:0}");
            lines.Add($"mikrofon sessiz: {Microphone.Muted?.ToString() ?? "yok"}");
            var use = PrivacySignals.Read();
            lines.Add($"mikrofon kullanımda: {use.MicrophoneApp ?? "-"} · kamera: {use.CameraApp ?? "-"}");
            System.IO.File.WriteAllLines(e.Args[1], lines);
            Shutdown(0);
            return;
        }

        if (e.Args.Length == 2 && e.Args[0] == "--ddc-list")
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            var monitors = await MonitorBrightness.ListAsync();
            System.IO.File.WriteAllLines(e.Args[1], monitors.Count == 0 ? ["DDC/CI monitör yok"]
                : System.Linq.Enumerable.Select(monitors, m => $"{m.Index}|{m.Name}|{m.Device}|{m.Minimum}-{m.Maximum}|{m.Current}|%{m.Percent}"));
            Shutdown(0);
            return;
        }

        if (e.Args.Length == 3 && e.Args[0] == "--ocr")
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            var read = await TextRecognition.ReadAsync(System.IO.File.ReadAllBytes(e.Args[1]));
            System.IO.File.WriteAllText(e.Args[2], read is null ? "dil yok: " + TextRecognition.AvailableLanguages
                : $"{read.Language}|{read.Lines}|{read.Text}");
            Shutdown(0);
            return;
        }

        if (e.Args.Length == 2 && e.Args[0] == "--loc-dump")
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            await Loc.DumpAsync(e.Args[1]);
            Shutdown(0);
            return;
        }

        if (e.Args.Length >= 1 && e.Args[0] == "--uninstall")
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            var answer = Dialogs.Message(Loc.T("Kiyan bu bilgisayardan kaldırılsın mı? Başlat menüsü ve masaüstü kısayolları, başlangıç girdisi ve kurulum klasörü silinir.\n\nAyarlarını da silmek için Evet, ayarları saklamak için Hayır seç."),
                "Kiyan", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
            if (answer != MessageBoxResult.Cancel)
            {
                SignalRunningCopy(quit: true);
                Installer.Uninstall(removeSettings: answer == MessageBoxResult.Yes);
            }
            Shutdown(0);
            return;
        }

        if (e.Args.Length >= 1 && e.Args[0] == "--install")
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            SignalRunningCopy(quit: true);
            string? error = Installer.Install(desktopShortcut: !Array.Exists(e.Args, argument => argument == "--no-desktop"));
            if (error is null)
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Installer.InstalledExe, "--replace")
                { UseShellExecute = false, WorkingDirectory = Installer.InstallFolder });
            else Dialogs.Message(Loc.T("Kurulum tamamlanamadı: ") + error, "Kiyan", MessageBoxButton.OK, MessageBoxImage.Warning);
            Shutdown(error is null ? 0 : 1);
            return;
        }

        if (e.Args.Length == 2 && e.Args[0] == "--usb-list")
        {
            // Geliştirici: takılı USB cihazlarının Kiyan'ın göreceği adı ve türü, ayrıca mikrofonu kullanan uygulama.
            var lines = new System.Collections.Generic.List<string>();
            using (var search = new System.Management.ManagementObjectSearcher("SELECT DeviceID FROM Win32_PnPEntity WHERE DeviceID LIKE 'USB\\\\VID%'"))
                foreach (System.Management.ManagementObject item in search.Get())
                    using (item)
                        if (item["DeviceID"] is string id && UsbDeviceWatcher.Describe(id) is { } device)
                            lines.Add($"{device.Kind,-9} {device.Name}  ({id})");
            lines.Add("mikrofon: " + (PrivacySignals.CaptureApp() ?? "kullanılmıyor"));
            System.IO.File.WriteAllLines(e.Args[1], lines);
            Shutdown(0);
            return;
        }
        if (e.Args.Length >= 1 && e.Args[0] == "--after-session")
        {
            // Windows "oturum kapanıyor" dedi ama kapanış iptal edilmiş olabilir: biraz bekle, oturum sürüyorsa Kiyan'ı geri aç.
            // Oturum gerçekten kapanırsa bu süreç de sonlandırılır.
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            await System.Threading.Tasks.Task.Delay(TimeSpan.FromSeconds(20));
            if (System.Diagnostics.Process.GetProcessesByName("Kiyan").Length <= 1)
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false });
            Shutdown(0);
            return;
        }
        bool empty = Array.Exists(e.Args, argument => argument == "--demo-empty");
        bool demo = empty || Array.Exists(e.Args, argument => argument == "--demo");
#if KIYAN_PREVIEW
        demo = true;
#endif
        if (!demo) SessionEnding += (_, _) =>
        {
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!, "--after-session") { UseShellExecute = false }); }
            catch (Exception error) { AppLog.Error("Oturum sonrası yeniden açıcı başlatılamadı", error); }
        };
        if (!demo && !TakeSingleInstance(Array.Exists(e.Args, argument => argument == "--replace")))
        {
            Shutdown(0);
            return;
        }
        if (!demo) AppLog.Start(this, SettingsHost.Version);
        var window = new CapsuleWindow(demo ? new DemoMedia { HasSession = !empty } : new WindowsMedia());
        MainWindow = window;
        if (Array.Exists(e.Args, argument => argument == "--keyboard"))
        {
            IntPtr previous = Native.Foreground;
            window.Loaded += (_, _) => Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,
                new Action(() => window.RequestKeyboardMode(previous)));
        }
        int settingsArg = Array.IndexOf(e.Args, "--settings");
        if (settingsArg >= 0)
        {
            string? page = settingsArg + 1 < e.Args.Length ? e.Args[settingsArg + 1] : null;
            window.Loaded += (_, _) => Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => window.OpenSettings(page)));
        }
        window.Show();
        if (!demo) ListenForOtherCopies(window);
    }

    private const string InstanceName = @"Local\Kiyan.Island";
    private const string ShowName = @"Local\Kiyan.Island.Show";
    private const string QuitName = @"Local\Kiyan.Island.Quit";
    private static System.Threading.Mutex? instance;

    /// <summary>Tek kopya: ikinci açılış çalışan Kiyan'ın ayarlarını öne getirir. --replace yeni kurulan kopyanın eskisini beklemesi içindir.</summary>
    private static bool TakeSingleInstance(bool replace)
    {
        instance = new System.Threading.Mutex(true, InstanceName, out bool created);
        if (created) return true;
        if (replace)
        {
            SignalRunningCopy(quit: true);
            try { if (instance.WaitOne(TimeSpan.FromSeconds(10))) return true; }
            catch (System.Threading.AbandonedMutexException) { return true; }
            return false;
        }
        if (!Kiyan.Startup.DuringLogon()) SignalRunningCopy(quit: false);
        return false;
    }

    private static void SignalRunningCopy(bool quit)
    {
        if (System.Threading.EventWaitHandle.TryOpenExisting(quit ? QuitName : ShowName, out var signal))
            using (signal) signal.Set();
        if (quit) System.Threading.Thread.Sleep(600);
    }

    private static void ListenForOtherCopies(CapsuleWindow window)
    {
        var show = new System.Threading.EventWaitHandle(false, System.Threading.EventResetMode.AutoReset, ShowName);
        var quit = new System.Threading.EventWaitHandle(false, System.Threading.EventResetMode.AutoReset, QuitName);
        var listener = new System.Threading.Thread(() =>
        {
            while (true)
            {
                int which = System.Threading.WaitHandle.WaitAny([show, quit]);
                if (which == 0) window.Dispatcher.BeginInvoke(new Action(window.BringToFront));
                else { AppLog.Info("Yeni kurulan ya da kaldırılan kopya kapatma istedi"); window.Dispatcher.BeginInvoke(new Action(window.Close)); return; }
            }
        }) { IsBackground = true, Name = "Kiyan tek kopya" };
        listener.Start();
        window.Closed += (_, _) =>
        {
            try { instance?.ReleaseMutex(); } catch (ApplicationException) { }
        };
    }
}
