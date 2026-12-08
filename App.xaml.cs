using System;
using System.Windows;
using System.Windows.Threading;

namespace Kiyan;

public partial class App : Application
{
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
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
            var lines = await Lyrics.FindAsync(e.Args[1], e.Args[2], double.Parse(e.Args[3], System.Globalization.CultureInfo.InvariantCulture),
                System.Threading.CancellationToken.None);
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

        if (e.Args.Length == 2 && e.Args[0] == "--loc-dump")
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            await Loc.DumpAsync(e.Args[1]);
            Shutdown(0);
            return;
        }

        bool empty = Array.Exists(e.Args, argument => argument == "--demo-empty");
        bool demo = empty || Array.Exists(e.Args, argument => argument == "--demo");
        var window = new CapsuleWindow(demo ? new DemoMedia { HasSession = !empty } : new WindowsMedia());
        MainWindow = window;
        if (Array.Exists(e.Args, argument => argument == "--keyboard"))
        {
            IntPtr previous = Native.Foreground;
            window.Loaded += (_, _) => Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,
                new Action(() => window.RequestKeyboardMode(previous)));
        }
        window.Show();
    }
}
