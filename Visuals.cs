using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Kiyan;

internal static class MotionSettings
{
    // Yalnızca yüklenmiş öğeleri statik sistem olayına bağla.
    internal static void Watch(FrameworkElement element, Action update)
    {
        void Changed(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(SystemParameters.ClientAreaAnimation))
                element.Dispatcher.BeginInvoke(update);
        }
        element.Loaded += (_, _) => { SystemParameters.StaticPropertyChanged += Changed; update(); };
        element.Unloaded += (_, _) => SystemParameters.StaticPropertyChanged -= Changed;
    }
}

/// <summary>
/// Bütün ses çubuklarının ortak saati. Saydam pencerede her çizim masaüstünü de yeniden birleştirir; çubuklar ayrı
/// saatlerle kendi karelerini üretmesin diye hepsi aynı anda, saniyede 10 kez ilerler. Dinleyen kalmayınca durur.
/// </summary>
internal static class EqClock
{
    internal const double Step = .1;
    private static readonly List<Action> listeners = [];
    private static readonly DispatcherTimer timer = Create();

    internal static int Listeners => listeners.Count;
    internal static bool Running => timer.IsEnabled;

    private static DispatcherTimer Create()
    {
        var created = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromSeconds(Step) };
        created.Tick += (_, _) => { foreach (var listener in listeners.ToArray()) listener(); };
        return created;
    }

    internal static void Set(Action listener, bool active)
    {
        if (!active) listeners.Remove(listener);
        else if (!listeners.Contains(listener)) listeners.Add(listener);
        timer.IsEnabled = listeners.Count > 0;
    }
}

/// <summary>Canlı ses seviyesini birkaç yuvarlak çubukla gösteren küçük ekolayzer.</summary>
public sealed class EqBars : FrameworkElement
{
    public static readonly DependencyProperty LevelProperty = DependencyProperty.Register(nameof(Level), typeof(double),
        typeof(EqBars), new FrameworkPropertyMetadata(0d));
    public static readonly DependencyProperty BarBrushProperty = DependencyProperty.Register(nameof(BarBrush), typeof(Brush),
        typeof(EqBars), new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty BarsProperty = DependencyProperty.Register(nameof(Bars), typeof(int),
        typeof(EqBars), new FrameworkPropertyMetadata(5, FrameworkPropertyMetadataOptions.AffectsRender));

    private static readonly double[] Phases = [0.0, 1.7, 0.6, 2.4, 1.1, 2.9, 0.3];
    private static readonly double[] Speeds = [5.1, 7.3, 6.2, 8.4, 5.7, 6.8, 7.9];
    private readonly Action advance;
    private bool pulsing;
    private double time;

    public EqBars()
    {
        advance = () => { time += EqClock.Step; InvalidateVisual(); };
        MotionSettings.Watch(this, UpdatePulse);
        IsVisibleChanged += (_, _) => UpdatePulse();
        Unloaded += (_, _) => UpdatePulse(false);
    }

    public double Level { get => (double)GetValue(LevelProperty); set => SetValue(LevelProperty, value); }
    public Brush BarBrush { get => (Brush)GetValue(BarBrushProperty); set => SetValue(BarBrushProperty, value); }
    public int Bars { get => (int)GetValue(BarsProperty); set => SetValue(BarsProperty, value); }

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property != LevelProperty) return;
        bool before = pulsing;
        UpdatePulse();
        // Çubuklar zaten oynuyorsa yeni seviye bir sonraki karede çizilir; arada fazladan kare üretilmez.
        if (!before || !pulsing) InvalidateVisual();
    }

    private void UpdatePulse() => UpdatePulse(IsVisible && Level > 0 && SystemParameters.ClientAreaAnimation);
    private void UpdatePulse(bool active) => EqClock.Set(advance, pulsing = active);

    protected override void OnRender(DrawingContext drawing)
    {
        int count = Math.Clamp(Bars, 2, Phases.Length);
        double width = ActualWidth, height = ActualHeight;
        if (width <= 0 || height <= 0) return;
        double gap = Math.Max(1.5, width / (count * 3.2));
        double bar = Math.Max(1.5, (width - gap * (count - 1)) / count);
        double level = Math.Clamp(Level / 100, 0, 1);
        for (int i = 0; i < count; i++)
        {
            double wave = .35 + .65 * Math.Abs(Math.Sin(time * Speeds[i] + Phases[i]));
            double h = level <= 0 ? Math.Min(3, height) : Math.Max(3, height * Math.Min(1, .25 + level * 1.1) * wave);
            double x = i * (bar + gap);
            // Yükseklikle artan opaklık (%60 → %100): küçük boyutta çubuklar blok gibi değil, hareketli görünür.
            drawing.PushOpacity(.6 + .4 * Math.Clamp(h / height, 0, 1));
            drawing.DrawRoundedRectangle(BarBrush, null, new Rect(x, height - h, bar, h), bar / 2, bar / 2);
            drawing.Pop();
        }
    }
}

/// <summary>EQ biçimli ilerleme çubuğu: ritmik dikey çubuklar.</summary>
public sealed class BarTrack : FrameworkElement
{
    public static readonly DependencyProperty BarBrushProperty = DependencyProperty.Register(nameof(BarBrush), typeof(Brush),
        typeof(BarTrack), new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));
    public Brush BarBrush { get => (Brush)GetValue(BarBrushProperty); set => SetValue(BarBrushProperty, value); }
    public bool Reversed { get; set; }

    protected override void OnRender(DrawingContext drawing)
    {
        double width = ActualWidth, height = ActualHeight;
        for (double x = 1; x < width - 1; x += 4)
        {
            double seed = Reversed ? (width - x) * 0.37 : x * 0.37;
            double level = .3 + .7 * Math.Abs(Math.Sin(seed) * Math.Cos(seed * .53));
            double h = Math.Max(2, height * level);
            drawing.DrawRoundedRectangle(BarBrush, null, new Rect(x, (height - h) / 2, 2.2, h), 1.1, 1.1);
        }
    }
}

/// <summary>Dalgalı ilerleme çubuğunun dolu kısmı.</summary>
public sealed class WaveLine : FrameworkElement
{
    public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(nameof(Stroke), typeof(Brush),
        typeof(WaveLine), new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty AnimatedProperty = DependencyProperty.Register(nameof(Animated), typeof(bool),
        typeof(WaveLine), new FrameworkPropertyMetadata(false, (d, _) => ((WaveLine)d).UpdatePulse()));

    private readonly DispatcherTimer pulse = new(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(45) };
    private double phase;

    public WaveLine()
    {
        pulse.Tick += (_, _) => { phase += .35; InvalidateVisual(); };
        MotionSettings.Watch(this, UpdatePulse);
        IsVisibleChanged += (_, _) => UpdatePulse();
    }

    public Brush Stroke { get => (Brush)GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }
    public bool Animated { get => (bool)GetValue(AnimatedProperty); set => SetValue(AnimatedProperty, value); }

    private void UpdatePulse() => pulse.IsEnabled = IsVisible && Animated && SystemParameters.ClientAreaAnimation;

    protected override void OnRender(DrawingContext drawing)
    {
        double width = ActualWidth, mid = ActualHeight / 2;
        if (width < 2) return;
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            context.BeginFigure(new Point(0, mid), false, false);
            for (double x = 1; x <= width; x += 1)
                context.LineTo(new Point(x, mid + Math.Sin(x / 4.2 - phase) * 2.6), true, false);
        }
        geometry.Freeze();
        var pen = new Pen(Stroke, 2.6) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        drawing.DrawGeometry(null, pen, geometry);
    }
}

/// <summary>Pil yüzdesini dolan bir halka olarak çizer.</summary>
public sealed class BatteryRing : FrameworkElement
{
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(nameof(Value), typeof(double),
        typeof(BatteryRing), new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender));
    public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }

    protected override void OnRender(DrawingContext drawing)
    {
        double size = Math.Min(ActualWidth, ActualHeight), r = size / 2 - 1.6;
        if (r <= 0) return;
        var center = new Point(ActualWidth / 2, ActualHeight / 2);
        drawing.DrawEllipse(null, new Pen(new SolidColorBrush(Color.FromArgb(0x55, 0xFF, 0xFF, 0xFF)), 2.4), center, r, r);
        double value = Math.Clamp(Value, 0, 100);
        var color = value <= 20 ? Color.FromRgb(0xFF, 0x6B, 0x6B) : Color.FromRgb(0x5E, 0xE0, 0x8C);
        var pen = new Pen(new SolidColorBrush(color), 2.4) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        if (value >= 99.5) { drawing.DrawEllipse(null, pen, center, r, r); return; }
        double angle = value / 100 * 2 * Math.PI;
        var start = new Point(center.X, center.Y - r);
        var end = new Point(center.X + r * Math.Sin(angle), center.Y - r * Math.Cos(angle));
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            context.BeginFigure(start, false, false);
            context.ArcTo(end, new Size(r, r), 0, angle > Math.PI, SweepDirection.Clockwise, true, false);
        }
        drawing.DrawGeometry(null, pen, geometry);
    }
}

internal static class Glyphs
{
    internal const string Music = "M 7,15 A 2.5,2.5 0 1 1 7,14.99 M 9.5,15 V 3 L 17,1.5 V 12.5 M 17,12.5 A 2.5,2.5 0 1 1 17,12.49";
    internal const string Timer = "M 10,3 A 8,8 0 1 1 9.99,3 M 10,7 V 11 L 12.5,12.5 M 8,1 H 12";
    internal const string Clipboard = "M 7,3 H 5 V 19 H 15 V 3 H 13 M 7,1.5 H 13 V 4.5 H 7 Z M 7.5,9 H 12.5 M 7.5,12 H 12.5 M 7.5,15 H 11";
    internal const string Apps = "M 2,2 H 8.5 V 8.5 H 2 Z M 11.5,2 H 18 V 8.5 H 11.5 Z M 2,11.5 H 8.5 V 18 H 2 Z M 11.5,11.5 H 18 V 18 H 11.5 Z";
    internal const string Speaker = "M 2,7 H 6 L 10,3 V 17 L 6,13 H 2 Z M 13,7 Q 16,10 13,13 M 15,4 Q 21,10 15,16";
    internal const string Muted = "M 2,7 H 6 L 10,3 V 17 L 6,13 H 2 Z M 13,7 L 19,13 M 19,7 L 13,13";
    internal const string Pin = "M 12,2 L 18,8 L 15,9 L 11.5,12.5 L 12,16 L 4,8 L 7.5,8.5 L 11,5 Z M 7,13 L 2,18";
    internal const string Gear = "M 17.13,8.03 L 19.47,8.45 L 19.47,11.55 L 17.13,11.97 L 16.44,13.65 L 17.79,15.60 L 15.60,17.79 L 13.65,16.44 L 11.97,17.13 L 11.55,19.47 L 8.45,19.47 L 8.03,17.13 L 6.35,16.44 L 4.40,17.79 L 2.21,15.60 L 3.56,13.65 L 2.87,11.97 L 0.53,11.55 L 0.53,8.45 L 2.87,8.03 L 3.56,6.35 L 2.21,4.40 L 4.40,2.21 L 6.35,3.56 L 8.03,2.87 L 8.45,0.53 L 11.55,0.53 L 11.97,2.87 L 13.65,3.56 L 15.60,2.21 L 17.79,4.40 L 16.44,6.35 Z M 10,6.9 A 3.1,3.1 0 1 1 9.99,6.9";
    internal const string Previous = "M 4,3 V 17 M 17,3 L 7,10 L 17,17 Z";
    internal const string Next = "M 16,3 V 17 M 3,3 L 13,10 L 3,17 Z";
    internal const string Play = "M 6,3 L 17,10 L 6,17 Z";
    internal const string Pause = "M 5,3 H 7 V 17 H 5 Z M 13,3 H 15 V 17 H 13 Z";
    internal const string Stop = "M 4,4 H 16 V 16 H 4 Z";
    internal const string Reset = "M 16.5,10 A 6.5,6.5 0 1 1 14.6,5.4 M 15,1.5 V 5.6 H 10.9";
    internal const string Flag = "M 4,19 V 2 M 4,3 H 15 L 12.5,7 L 15,11 H 4";
    internal const string Plus = "M 10,3 V 17 M 3,10 H 17";
    internal const string Copy = "M 7,7 H 17 V 18 H 7 Z M 4,13 V 3 H 13";
    internal const string Trash = "M 3,5 H 17 M 8,5 V 3 H 12 V 5 M 5,5 L 6,18 H 14 L 15,5 M 8.5,8.5 V 15 M 11.5,8.5 V 15";
    internal const string Sweep = "M 3,5 H 17 M 8,5 V 3 H 12 V 5 M 5,5 L 6,18 H 14 L 15,5";
    internal const string Search = "M 8.5,2.5 A 6,6 0 1 1 8.49,2.5 M 13,13 L 18,18";
    internal const string Text = "M 4,4 H 16 M 10,4 V 17 M 7,17 H 13";
    internal const string Link = "M 8.5,11.5 L 11.5,8.5 M 7,9.5 L 5,11.5 A 3,3 0 0 0 9.5,16 L 11.5,14 M 13,10.5 L 15,8.5 A 3,3 0 0 0 10.5,4 L 8.5,6";
    internal const string Code = "M 7,5 L 2,10 L 7,15 M 13,5 L 18,10 L 13,15";
    internal const string Palette = "M 10,2 A 8,8 0 1 0 10,18 C 11.5,18 11.5,16 10.5,15 C 9.5,14 10.5,12.5 12,12.5 H 14 A 4,4 0 0 0 18,8.5 C 18,5 14.5,2 10,2 Z M 6,9 A .8,.8 0 1 1 5.99,9 M 9,5.5 A .8,.8 0 1 1 8.99,5.5 M 13,6.5 A .8,.8 0 1 1 12.99,6.5";
    internal const string Image = "M 2,4 H 18 V 16 H 2 Z M 2,13 L 7,8.5 L 11,12 L 13.5,10 L 18,14 M 13.5,7 A 1.2,1.2 0 1 1 13.49,7";
    internal const string All = "M 3,5 H 17 M 3,10 H 17 M 3,15 H 17";
    internal const string Folder = "M 2,6 H 8 L 10,8 H 18 V 16 H 2 Z M 2,6 V 4 H 8";
    internal const string ChevronLeft = "M 12,4 L 6,10 L 12,16";
    internal const string ChevronRight = "M 8,4 L 14,10 L 8,16";
    internal const string Bolt = "M 11,1 L 4,11 H 9.5 L 8.5,19 L 16,8.5 H 10.5 Z";
    internal const string Pulse = "M 1,10 L 4,10 L 6,3 L 10,16 L 13,7 L 16,10 L 19,10";
    internal const string Headphones = "M 3,13 V 10 A 7,7 0 0 1 17,10 V 13 M 3,12 H 6 V 18 H 3 Z M 14,12 H 17 V 18 H 14 Z";
    internal const string Mic = "M 7.5,3.5 A 2.5,2.5 0 0 1 12.5,3.5 V 10 A 2.5,2.5 0 0 1 7.5,10 Z M 4.5,9 A 5.5,5.5 0 0 0 15.5,9 M 10,14.5 V 18 M 7,18 H 13";
    internal const string MicOff = "M 7.5,3.5 A 2.5,2.5 0 0 1 12.5,3.5 V 10 A 2.5,2.5 0 0 1 7.5,10 Z M 4.5,9 A 5.5,5.5 0 0 0 15.5,9 M 10,14.5 V 18 M 3,3 L 17,17";
    internal const string Camera = "M 2,6 H 13 V 15 H 2 Z M 13,9 L 18,6 V 15 L 13,12";
    internal const string Keyboard = "M 2,5 H 18 V 15 H 2 Z M 5,8 H 6 M 8,8 H 9 M 11,8 H 12 M 14,8 H 15 M 5,11 H 6 M 14,11 H 15 M 8,12 H 12";
    internal const string Plug = "M 7,2 V 6 M 13,2 V 6 M 5,6 H 15 V 9 A 5,5 0 0 1 5,9 Z M 10,14 V 18";
    internal const string Battery = "M 2,6 H 16 V 14 H 2 Z M 16,8.5 H 18 V 11.5 H 16";
    internal const string Download = "M 10,2 V 13 M 5.5,8.5 L 10,13 L 14.5,8.5 M 3,17 H 17";
    internal const string Record = "M 10,4 A 6,6 0 1 1 9.99,4";
    internal const string Network = "M 1.5,8 A 12,12 0 0 1 18.5,8 M 4.5,11 A 8,8 0 0 1 15.5,11 M 7.5,14 A 4,4 0 0 1 12.5,14 M 10,17 V 17.1";
    internal const string Usb = "M 10,2 V 15 M 10,15 A 1.8,1.8 0 1 0 10.01,15 M 10,7 L 6,10 V 12 M 10,9 L 14,11 V 12.5 M 12.5,12.5 H 15.5 V 15 H 12.5 Z";
    internal const string Moon = "M 15,13 A 7,7 0 1 1 8,3 A 5.5,5.5 0 0 0 15,13 Z";
    internal const string Server = "M 3,3 H 17 V 8 H 3 Z M 3,11 H 17 V 16 H 3 Z M 6,5.5 H 6.1 M 6,13.5 H 6.1";
    internal const string Lyrics = "M 3,5 H 17 M 3,10 H 13 M 3,15 H 9 M 15,17 A 2,2 0 1 1 14.99,17 M 17,17 V 11 L 19,10.5";
    internal const string Sun = "M 10,6.5 A 3.5,3.5 0 1 1 9.99,6.5 M 10,1 V 3 M 10,17 V 19 M 1,10 H 3 M 17,10 H 19 M 3.6,3.6 L 5,5 M 15,15 L 16.4,16.4 M 3.6,16.4 L 5,15 M 15,5 L 16.4,3.6";
    internal const string Edit = "M 3,17 L 4,13 L 13,4 L 16,7 L 7,16 Z M 11.5,5.5 L 14.5,8.5";

    // Donmuş çizimler farklı düğmeler ve Dispatcher iş parçacıkları arasında paylaşılabilir.
    private static readonly Dictionary<string, Geometry> icons = new(StringComparer.Ordinal);

    internal static Geometry Parse(string data)
    {
        lock (icons)
        {
            if (icons.TryGetValue(data, out var cached)) return cached;
            var geometry = Geometry.Parse(data);
            geometry.Freeze();
            if (icons.Count < 128) icons.Add(data, geometry);
            return geometry;
        }
    }
}

internal static class AppIcons
{
    private static readonly Dictionary<string, ImageSource?> Cache = new(StringComparer.OrdinalIgnoreCase);

    internal static ImageSource? For(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return null;
        if (Cache.TryGetValue(path, out var cached)) return cached;
        ImageSource? image = null;
        try
        {
            // Kısayolun kendi simgesinde Windows'un kısayol oku olur; simge kısayolun hedefinden (ya da simge yolundan) alınır.
            string iconPath = Path.GetExtension(path).Equals(".lnk", StringComparison.OrdinalIgnoreCase) ? LinkIconSource(path) ?? path : path;
            using var icon = System.Drawing.Icon.ExtractAssociatedIcon(iconPath);
            if (icon is not null)
            {
                var source = Imaging.CreateBitmapSourceFromHIcon(icon.Handle, Int32Rect.Empty,
                    BitmapSizeOptions.FromEmptyOptions());
                source.Freeze();
                image = source;
            }
        }
        catch (Exception error) when (error is ArgumentException or IOException or UnauthorizedAccessException
            or System.ComponentModel.Win32Exception or System.Runtime.InteropServices.COMException) { }
        Cache[path] = image;
        return image;
    }

    /// <summary>.lnk'nin simge dosyası ya da hedef programı (WScript.Shell ile okunur); bulunamazsa null.</summary>
    private static string? LinkIconSource(string link)
    {
        try
        {
            var type = Type.GetTypeFromProgID("WScript.Shell");
            if (type is null) return null;
            dynamic shell = Activator.CreateInstance(type)!;
            try
            {
                dynamic shortcut = shell.CreateShortcut(link);
                string iconLocation = (string)shortcut.IconLocation;
                string iconFile = Environment.ExpandEnvironmentVariables(iconLocation.Split(',')[0]);
                if (iconFile.Length > 0 && File.Exists(iconFile) && !iconFile.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) return iconFile;
                string target = Environment.ExpandEnvironmentVariables((string)shortcut.TargetPath);
                return target.Length > 0 && File.Exists(target) ? target : null;
            }
            finally { System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shell); }
        }
        catch (Exception error) when (error is System.Runtime.InteropServices.COMException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException
            or InvalidCastException or ArgumentException) { return null; }
    }
}
