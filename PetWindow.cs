using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace Kiyan;

/// <summary>Adanın kenarında yürüyen, uyuyan ve tıklanınca zıplayan küçük masaüstü arkadaşı.</summary>
public sealed class PetView : FrameworkElement
{
    internal PetKind Kind { get; set; } = PetKind.Cat;
    internal double Step { get; set; }
    internal bool FacingLeft { get; set; }
    internal bool Sleeping { get; set; }
    internal bool Blink { get; set; }
    internal double Hop { get; set; }

    protected override void OnRender(DrawingContext g)
    {
        var (bodyColor, earColor) = Kind switch
        {
            PetKind.Dog => (Color.FromRgb(0xE2, 0xA2, 0x5C), Color.FromRgb(0x9C, 0x62, 0x2C)),
            PetKind.Robot => (Color.FromRgb(0xA7, 0xB4, 0xC6), Color.FromRgb(0x6F, 0xDD, 0xC0)),
            PetKind.Bunny => (Color.FromRgb(0xF2, 0xEE, 0xF4), Color.FromRgb(0xF5, 0xAE, 0xCA)),
            _ => (Color.FromRgb(0xDC, 0xD6, 0xD0), Color.FromRgb(0xF5, 0xAE, 0xCA))
        };
        var body = new SolidColorBrush(bodyColor);
        var ear = new SolidColorBrush(earColor);
        var ink = new SolidColorBrush(Color.FromRgb(0x18, 0x18, 0x1C));
        var outline = new Pen(new SolidColorBrush(Color.FromArgb(0x90, 0, 0, 0)), 1);
        g.PushTransform(new TranslateTransform(0, -Hop));
        if (FacingLeft) g.PushTransform(new ScaleTransform(-1, 1, ActualWidth / 2, 0));
        double ground = ActualHeight - 2, legSwing = Sleeping ? 0 : Math.Sin(Step) * 2.2;

        if (!Sleeping)
            foreach (var (x, phase) in new[] { (13.0, 1.0), (19.0, -1.0), (27.0, -1.0), (33.0, 1.0) })
                g.DrawRoundedRectangle(body, outline, new Rect(x + legSwing * phase, ground - 7, 3.4, 7), 1.6, 1.6);
        double bodyTop = Sleeping ? ground - 10 : ground - 15;
        if (Kind == PetKind.Robot)
            g.DrawRoundedRectangle(body, outline, new Rect(10, bodyTop, 26, Sleeping ? 10 : 11), 3, 3);
        else
            g.DrawEllipse(body, outline, new Point(23, bodyTop + 5.5), 13.5, Sleeping ? 5.5 : 6.5);
        if (Kind is PetKind.Cat or PetKind.Dog)
        {
            var tail = new StreamGeometry();
            using (var c = tail.Open())
            {
                c.BeginFigure(new Point(10, bodyTop + 4), false, false);
                c.QuadraticBezierTo(new Point(3, bodyTop - 2 + Math.Sin(Step * .7) * 2), new Point(5, bodyTop - 7), true, false);
            }
            g.DrawGeometry(null, new Pen(body, 3) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, tail);
        }

        double hx = 36, hy = Sleeping ? ground - 9 : bodyTop - 2;
        switch (Kind)
        {
            case PetKind.Bunny:
                g.DrawRoundedRectangle(body, outline, new Rect(hx - 5, hy - 17, 4, 12), 2, 2);
                g.DrawRoundedRectangle(body, outline, new Rect(hx + 1, hy - 18, 4, 13), 2, 2);
                g.DrawRoundedRectangle(ear, null, new Rect(hx + 2, hy - 16, 2, 9), 1, 1);
                break;
            case PetKind.Dog:
                g.DrawEllipse(ear, outline, new Point(hx - 6, hy - 1), 3, 5.5);
                break;
            case PetKind.Robot:
                g.DrawLine(new Pen(body, 1.4), new Point(hx, hy - 8), new Point(hx, hy - 13));
                g.DrawEllipse(ear, null, new Point(hx, hy - 14), 2, 2);
                break;
            default:
                foreach (double dx in new[] { -5.5, 3.5 })
                {
                    var tri = new StreamGeometry();
                    using (var c = tri.Open())
                    {
                        c.BeginFigure(new Point(hx + dx, hy - 4), true, true);
                        c.LineTo(new Point(hx + dx + 1.5, hy - 11), true, false);
                        c.LineTo(new Point(hx + dx + 5, hy - 5), true, false);
                    }
                    g.DrawGeometry(body, outline, tri);
                }
                break;
        }
        if (Kind == PetKind.Robot) g.DrawRoundedRectangle(body, outline, new Rect(hx - 8, hy - 8, 16, 13), 3, 3);
        else g.DrawEllipse(body, outline, new Point(hx, hy), 8, 7.5);
        var eye = Kind == PetKind.Robot ? ear : ink;
        if (Sleeping || Blink)
        {
            var pen = new Pen(eye, 1.2);
            g.DrawLine(pen, new Point(hx - 4.5, hy), new Point(hx - 1.5, hy));
            g.DrawLine(pen, new Point(hx + 1.8, hy), new Point(hx + 4.8, hy));
        }
        else
        {
            g.DrawEllipse(eye, null, new Point(hx - 3, hy - .5), 1.4, 1.6);
            g.DrawEllipse(eye, null, new Point(hx + 3.3, hy - .5), 1.4, 1.6);
        }
        if (Kind != PetKind.Robot) g.DrawEllipse(ear, null, new Point(hx + .2, hy + 2.6), 1.2, .9);
        if (FacingLeft) g.Pop();
        if (Sleeping)
        {
            var z = new FormattedText("z z", System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface("Segoe UI"), 8, new SolidColorBrush(Color.FromRgb(0x9C, 0xC9, 0xFF)), 1.25);
            g.DrawText(z, new Point(FacingLeft ? 2 : 38, hy - 16 - Math.Abs(Math.Sin(Step * .3)) * 3));
        }
        g.Pop();
    }
}

internal sealed class PetWindow : Window
{
    private const double PetWidth = 48, PetHeight = 34;
    private readonly PetView view = new() { Width = PetWidth, Height = PetHeight };
    private readonly DispatcherTimer tick = new(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(45) };
    private readonly Random random = new();
    private IntPtr handle;
    private double minX, maxX, x, y, speed = .7;
    private int restTicks, mood;
    private double hopVelocity;
    private bool placed;

    internal PetWindow()
    {
        Title = "Kiyan Arkadaşı";
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        ResizeMode = ResizeMode.NoResize;
        Width = PetWidth; Height = PetHeight + 14;
        view.VerticalAlignment = VerticalAlignment.Bottom;
        Content = view;
        ToolTip = "Tıkla: zıpla";
        tick.Tick += (_, _) => Step();
        MouseLeftButtonUp += (_, _) => { if (SystemParameters.ClientAreaAnimation && view.Hop == 0) { hopVelocity = 3.4; view.Sleeping = false; restTicks = 0; } };
        SourceInitialized += (_, _) =>
        {
            handle = new WindowInteropHelper(this).Handle;
            int style = GetWindowLongW(handle, -20);
            SetWindowLongW(handle, -20, style | 0x80 | 0x08000000);
        };
        MotionSettings.Watch(this, UpdateMotion);
        IsVisibleChanged += (_, _) => UpdateMotion();
    }

    private void UpdateMotion()
    {
        tick.IsEnabled = IsVisible && SystemParameters.ClientAreaAnimation;
        if (!tick.IsEnabled)
        {
            hopVelocity = 0;
            view.Hop = 0;
            view.Blink = false;
            view.InvalidateVisual();
        }
    }

    internal PetKind Kind { get => view.Kind; set { view.Kind = value; view.InvalidateVisual(); } }

    /// <summary>Adanın ekran sınırlarını (fiziksel piksel) ve yürüyüş çizgisini verir.</summary>
    internal void Follow(Rect island, bool below, double dpi)
    {
        double w = PetWidth * dpi, h = (PetHeight + 14) * dpi;
        minX = island.Left + 14 * dpi;
        maxX = Math.Max(minX, island.Right - w - 14 * dpi);
        y = below ? island.Bottom - 17 * dpi : island.Top - h + 3 * dpi;
        if (!placed || x < minX || x > maxX) { x = minX + (maxX - minX) * random.NextDouble(); placed = true; }
        Move();
    }

    private void Step()
    {
        view.Step += .35;
        view.Blink = !view.Sleeping && random.Next(70) == 0;
        if (hopVelocity != 0 || view.Hop > 0)
        {
            view.Hop = Math.Max(0, view.Hop + hopVelocity * 2);
            hopVelocity -= .45;
            if (view.Hop == 0) hopVelocity = 0;
        }
        else if (restTicks > 0)
        {
            restTicks--;
            if (restTicks == 0) { view.Sleeping = false; mood = random.Next(3); }
        }
        else
        {
            double dpi = handle == IntPtr.Zero ? 1 : Native.DpiScale(handle);
            x += (view.FacingLeft ? -speed : speed) * dpi;
            if (x <= minX) { x = minX; view.FacingLeft = false; }
            if (x >= maxX) { x = maxX; view.FacingLeft = true; }
            if (random.Next(mood == 2 ? 220 : 420) == 0)
            {
                restTicks = random.Next(2) == 0 ? 60 + random.Next(60) : 220 + random.Next(300);
                view.Sleeping = restTicks > 200;
            }
            Move();
        }
        view.InvalidateVisual();
    }

    private void Move()
    {
        if (handle != IntPtr.Zero)
            SetWindowPos(handle, new IntPtr(-1), (int)Math.Round(x), (int)Math.Round(y), 0, 0, 0x0001 | 0x0010);
    }

    [DllImport("user32.dll")] private static extern int GetWindowLongW(IntPtr window, int index);
    [DllImport("user32.dll")] private static extern int SetWindowLongW(IntPtr window, int index, int value);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int cx, int cy, uint flags);
}
