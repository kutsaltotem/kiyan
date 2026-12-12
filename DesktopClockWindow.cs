using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using Microsoft.Win32;
using Screen = System.Windows.Forms.Screen;
using Rectangle = System.Drawing.Rectangle;

namespace Kiyan;

/// <summary>Masaüstü duvar kağıdının üzerinde duran, taşınabilir ve tekerlekle ölçeklenen saat aracı.</summary>
internal sealed class DesktopClockWindow : Window
{
    private static CultureInfo Turkish => Loc.Culture;
    private readonly SettingsHost host;
    private readonly Func<DateTimeOffset> now;
    private readonly DispatcherTimer tick = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private readonly Border frame = new() { Padding = new Thickness(18, 10, 18, 12), CornerRadius = new CornerRadius(18) };
    private readonly ScaleTransform scale = new(1, 1);
    private long rendered = -1;
    private IntPtr handle;

    internal DesktopClockWindow(SettingsHost host, Func<DateTimeOffset>? clock = null)
    {
        this.host = host;
        now = clock ?? (() => DateTimeOffset.Now);
        Title = Loc.T("Kiyan Masaüstü Saati");
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ShowActivated = false;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.WidthAndHeight;
        FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI");
        Foreground = Brushes.White;
        frame.LayoutTransform = scale;
        frame.Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0));
        Content = frame;
        frame.Effect = new DropShadowEffect { BlurRadius = 14, ShadowDepth = 0, Opacity = .55, Color = Colors.Black };
        tick.Tick += (_, _) => Render();
        SourceInitialized += (_, _) =>
        {
            handle = new WindowInteropHelper(this).Handle;
            int style = GetWindowLongW(handle, -20);
            SetWindowLongW(handle, -20, style | 0x80 | 0x08000000);
            SendToBack();
        };
        Activated += (_, _) => SendToBack();
        MouseLeftButtonDown += (_, e) =>
        {
            if (host.Preferences.DeskLocked || e.ButtonState != MouseButtonState.Pressed) return;
            try { DragMove(); } catch (InvalidOperationException) { return; }
            SendToBack();
            host.Update(o => o with { DeskLeft = (int)Math.Round(Left), DeskTop = (int)Math.Round(Top) });
        };
        MouseWheel += (_, e) =>
        {
            int next = Math.Clamp(host.Preferences.DeskScale + Math.Sign(e.Delta) * 10, 50, 250);
            host.Update(o => o with { DeskScale = next });
        };
        MouseRightButtonUp += (_, e) => { e.Handled = true; var menu = Menu(); Loc.Apply(menu); menu.IsOpen = true; };
        Loaded += (_, _) =>
        {
            Apply();
            tick.Start();
            if (!host.IsDemo) SystemEvents.DisplaySettingsChanged += DisplaysChanged;
        };
        Closed += (_, _) =>
        {
            tick.Stop();
            if (!host.IsDemo) SystemEvents.DisplaySettingsChanged -= DisplaysChanged;
        };
    }

    internal void Apply()
    {
        var p = host.Preferences;
        scale.ScaleX = scale.ScaleY = p.DeskScale / 100.0;
        rendered = -1;
        Render();
        UpdateLayout();
        Cursor = p.DeskLocked ? Cursors.Arrow : Cursors.SizeAll;
        RestorePosition();
    }

    private void DisplaysChanged(object? sender, EventArgs e) =>
        Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() =>
        {
            if (IsLoaded && tick.IsEnabled) RestorePosition();
        }));

    internal static bool Reachable(Rectangle clock, Rectangle work)
    {
        var visible = Rectangle.Intersect(clock, work);
        return visible.Width >= Math.Min(48, clock.Width) && visible.Height >= Math.Min(24, clock.Height);
    }

    private void RestorePosition()
    {
        var p = host.Preferences;
        bool useDefault = p.DeskLeft == int.MinValue || p.DeskTop == int.MinValue;
        if (!useDefault)
        {
            Left = p.DeskLeft;
            Top = p.DeskTop;
            if (!host.IsDemo && Native.WindowBounds(handle, out var bounds))
            {
                var clock = new Rectangle((int)bounds.X, (int)bounds.Y, (int)bounds.Width, (int)bounds.Height);
                var screens = Screen.AllScreens;
                useDefault = screens.Length > 0 && !Array.Exists(screens, screen => Reachable(clock, screen.WorkingArea));
            }
        }
        // Geçici yerleşimi kaydetme. Monitör döndüğünde kayıtlı konum tekrar denenir.
        if (useDefault)
        {
            var work = SystemParameters.WorkArea;
            Left = Math.Max(work.Left, work.Right - ActualWidth - 48);
            Top = Math.Max(work.Top, Math.Min(work.Top + 64, work.Bottom - ActualHeight));
        }
        SendToBack();
    }

    // Apply görünüm değişikliklerinde önbelleği sıfırlar. Yerel saati kullan,
    // böylece saat dilimi değiştiğinde de gösterim yenilensin.
    internal static long DisplayTick(DateTimeOffset time, bool seconds) =>
        time.Ticks / (seconds ? TimeSpan.TicksPerSecond : TimeSpan.TicksPerMinute);

    private void Render()
    {
        var p = host.Preferences;
        var time = now();
        long key = DisplayTick(time, p.DeskSeconds);
        if (key == rendered) return;
        rendered = key;
        string hm = p.Clock24 ? time.ToString("HH:mm", Turkish) : time.ToString("hh:mm", Turkish);
        Foreground = new SolidColorBrush(p.DeskInk switch
        {
            DeskColor.Mint => Color.FromRgb(0x6F, 0xDD, 0xC0), DeskColor.Blue => Color.FromRgb(0x7F, 0xB8, 0xFF),
            DeskColor.Amber => Color.FromRgb(0xF6, 0xCF, 0x84), _ => Colors.White
        });
        frame.Background = p.DeskGlass ? new SolidColorBrush(Color.FromArgb(0xB8, 0x10, 0x12, 0x16)) : new SolidColorBrush(Color.FromArgb(1, 0, 0, 0));
        string seconds = time.ToString("ss", Turkish);
        string date = time.ToString("d MMMM yyyy", Turkish).ToUpper(Turkish);
        var stack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
        switch (p.DeskStyle)
        {
            case DeskClockStyle.Flip:
                var tiles = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
                tiles.Children.Add(Tile(hm[..2]));
                tiles.Children.Add(Tile(hm[3..]));
                if (p.DeskSeconds) tiles.Children.Add(Tile(seconds, 30));
                stack.Children.Add(tiles);
                if (p.DeskDate) stack.Children.Add(Small(date, 12, 6));
                break;
            case DeskClockStyle.Dots:
                var dots = new DotClock { Text = p.DeskSeconds ? $"{hm}:{seconds}" : hm, DotBrush = new SolidColorBrush(Color.FromRgb(0x6F, 0xDD, 0xC0)),
                    Width = (p.DeskSeconds ? 8 : 5) * 16, Height = 20, LayoutTransform = new ScaleTransform(2.6, 2.6), HorizontalAlignment = HorizontalAlignment.Center };
                stack.Children.Add(dots);
                if (p.DeskDate) stack.Children.Add(Small(date, 12, 8));
                break;
            case DeskClockStyle.Editorial:
                string day = string.Join(" ", time.ToString("dddd", Turkish).ToUpper(Turkish).ToCharArray());
                stack.Children.Add(Small(day, 15, 0, FontWeights.Light));
                stack.Children.Add(new TextBlock { Text = p.DeskSeconds ? $"{hm}:{seconds}" : hm, FontSize = 40, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center });
                if (p.DeskDate) stack.Children.Add(Small(date, 11, 2));
                break;
            default:
                if (p.DeskDate) stack.Children.Add(Small(date + ".", 13, 0));
                var line = new TextBlock { HorizontalAlignment = HorizontalAlignment.Center };
                line.Inlines.Add(new System.Windows.Documents.Run(hm) { FontSize = 56, FontWeight = FontWeights.Light });
                if (p.DeskSeconds) line.Inlines.Add(new System.Windows.Documents.Run(" " + seconds) { FontSize = 22, Foreground = Foreground, BaselineAlignment = BaselineAlignment.Baseline });
                stack.Children.Add(line);
                break;
        }
        frame.Child = stack;
        string accessibleTime = time.ToString(p.Clock24
            ? (p.DeskSeconds ? "HH:mm:ss" : "HH:mm")
            : (p.DeskSeconds ? "hh:mm:ss tt" : "hh:mm tt"), Turkish);
        AutomationProperties_SetName(stack, $"{Loc.T("Saat")} {accessibleTime}");
    }

    private static void AutomationProperties_SetName(DependencyObject element, string name) =>
        System.Windows.Automation.AutomationProperties.SetName(element, name);

    private static FrameworkElement Tile(string text, double size = 44) => new Border
    {
        Background = new SolidColorBrush(Color.FromArgb(0xE6, 0x16, 0x17, 0x1B)), CornerRadius = new CornerRadius(10),
        Margin = new Thickness(3), Padding = new Thickness(10, 0, 10, 4), BorderBrush = new SolidColorBrush(Color.FromArgb(0x50, 0xFF, 0xFF, 0xFF)),
        BorderThickness = new Thickness(0, 0, 0, 1),
        Child = new TextBlock { Text = text, FontSize = size, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Bottom }
    };

    private static TextBlock Small(string text, double size, double top, FontWeight? weight = null) => new()
    {
        Text = text, FontSize = size, FontWeight = weight ?? FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center,
        Margin = new Thickness(0, top, 0, 0), Foreground = new SolidColorBrush(Color.FromArgb(0xE0, 0xFF, 0xFF, 0xFF))
    };

    private ContextMenu Menu()
    {
        var p = host.Preferences;
        var menu = new ContextMenu();
        var lockItem = new MenuItem { Header = p.DeskLocked ? "Konum kilidini aç" : "Konumu kilitle" };
        lockItem.Click += (_, _) => host.Update(o => o with { DeskLocked = !o.DeskLocked });
        menu.Items.Add(lockItem);
        var styles = new MenuItem { Header = "Saat stili" };
        foreach (var (label, style) in new[] { ("Sade & Minimal", DeskClockStyle.Minimal), ("Retro Flip", DeskClockStyle.Flip),
            ("Nokta Matris", DeskClockStyle.Dots), ("Editoryal gün", DeskClockStyle.Editorial) })
        {
            var item = new MenuItem { Header = label, IsCheckable = true, IsChecked = p.DeskStyle == style };
            item.Click += (_, _) => host.Update(o => o with { DeskStyle = style });
            styles.Items.Add(item);
        }
        menu.Items.Add(styles);
        var reset = new MenuItem { Header = "Konumu ve boyutu sıfırla" };
        reset.Click += (_, _) => host.Update(o => o with { DeskLeft = int.MinValue, DeskTop = int.MinValue, DeskScale = 100 });
        menu.Items.Add(reset);
        var hide = new MenuItem { Header = "Masaüstü saatini gizle" };
        hide.Click += (_, _) => host.Update(o => o with { DesktopClock = false });
        menu.Items.Add(hide);
        return menu;
    }

    private void SendToBack()
    {
        if (handle != IntPtr.Zero) SetWindowPos(handle, new IntPtr(1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
    }

    [DllImport("user32.dll")] private static extern int GetWindowLongW(IntPtr window, int index);
    [DllImport("user32.dll")] private static extern int SetWindowLongW(IntPtr window, int index, int value);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int cx, int cy, uint flags);
}
