using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Threading;

namespace Kiyan;

/// <summary>
/// Dosya/klasör seçme ve onay pencerelerini her zaman önde açar. İki sorun vardı:
/// (1) Kiyan'ın kapsülü hep en üstte durduğu için sahipsiz pencere onun arkasında kalıyordu;
/// (2) kapsül odak almadığından Kiyan çoğu zaman ön plandaki uygulama değil, Windows da yeni pencereyi öne getirmeyip
/// o an açık uygulamanın (tarayıcı, Claude…) arkasında bırakıyordu.
/// Çözüm: pencere etkin Kiyan penceresine bağlanır; açık kaldığı sürece Kiyan pencereleri “en üstte”den çıkar; pencere
/// görünür olur olmaz Alt+Tab yoluyla öne getirilip en üste sabitlenir.
/// </summary>
internal static class Dialogs
{
    /// <summary>Açık modal pencere sayısı; açıkken kapsül yeniden “en üste” konmaz.</summary>
    internal static int Open { get; private set; }

    internal static Window? Owner()
    {
        var app = Application.Current;
        if (app is null) return null;
        return app.Windows.OfType<Window>().FirstOrDefault(window => window.IsActive && window.IsVisible)
            ?? (app.MainWindow is { IsVisible: true } main ? main : null);
    }

    internal static bool Show(Microsoft.Win32.CommonDialog dialog) =>
        InFront(() => (Owner() is { } owner ? dialog.ShowDialog(owner) : dialog.ShowDialog()) == true);

    internal static MessageBoxResult Message(string text, string caption = "Kiyan", MessageBoxButton buttons = MessageBoxButton.OK,
        MessageBoxImage image = MessageBoxImage.None, MessageBoxResult defaultResult = MessageBoxResult.None) =>
        InFront(() => Owner() is { } owner
            ? MessageBox.Show(owner, text, caption, buttons, image, defaultResult)
            // Sahip yoksa (kurulum/kaldırma sırasında) pencere en üstte açılsın.
            : MessageBox.Show(text, caption, buttons, image, defaultResult, MessageBoxOptions.DefaultDesktopOnly));

    /// <summary>Modal pencere açıkken Kiyan'ın en üstteki pencerelerini indirir ve açılan pencereyi öne getirir.</summary>
    private static T InFront<T>(Func<T> show)
    {
        var app = Application.Current;
        var lowered = app?.Windows.OfType<Window>().Where(window => window.Topmost).ToList() ?? new List<Window>();
        foreach (var window in lowered) window.Topmost = false;
        var known = OwnDialogs();
        int tries = 0;
        DispatcherTimer? timer = null;
        if (app is not null)
        {
            // Modal pencere iç ileti döngüsünde de zamanlayıcılar çalışır: pencere görünür olunca bir kez öne getir.
            timer = new DispatcherTimer(DispatcherPriority.Normal, app.Dispatcher) { Interval = TimeSpan.FromMilliseconds(120) };
            timer.Tick += (_, _) =>
            {
                var fresh = OwnDialogs().Except(known).FirstOrDefault();
                if (fresh != IntPtr.Zero)
                {
                    SetWindowPos(fresh, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0040); // HWND_TOPMOST, NOSIZE|NOMOVE|SHOWWINDOW
                    Native.BringToFront(fresh);
                    AppLog.Info($"İletişim penceresi öne getirildi: {fresh} · ön plan {(Native.Foreground == fresh ? "evet" : "hayır, " + Native.Foreground)} · {tries * 120} ms");
                    timer!.Stop();
                }
                else if (++tries > 40) { AppLog.Info("İletişim penceresi bulunamadı (3 sn)"); timer!.Stop(); }
            };
            timer.Start();
        }
        Open++;
        try { return show(); }
        finally
        {
            Open--;
            timer?.Stop();
            foreach (var window in lowered) window.Topmost = true;
        }
    }

    /// <summary>Bu süreçteki görünür standart iletişim pencereleri (#32770: dosya seçici, MessageBox).</summary>
    private static HashSet<IntPtr> OwnDialogs()
    {
        var found = new HashSet<IntPtr>();
        uint own = (uint)Environment.ProcessId;
        EnumWindows((window, _) =>
        {
            GetWindowThreadProcessId(window, out uint process);
            if (process == own && IsWindowVisible(window))
            {
                var name = new StringBuilder(64);
                GetClassName(window, name, name.Capacity);
                if (name.ToString() == "#32770") found.Add(window);
            }
            return true;
        }, IntPtr.Zero);
        return found;
    }

    private delegate bool EnumProc(IntPtr window, IntPtr parameter);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc callback, IntPtr parameter);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr window, StringBuilder name, int capacity);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
}
