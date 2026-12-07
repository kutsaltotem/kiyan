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

        bool demo = Array.Exists(e.Args, argument => argument == "--demo");
        var window = new CapsuleWindow(demo ? new DemoMedia() : new WindowsMedia());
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
