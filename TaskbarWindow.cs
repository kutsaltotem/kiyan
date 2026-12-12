using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Screen = System.Windows.Forms.Screen;

namespace Kiyan;

internal sealed record TaskbarMedia(string Title, ImageSource? Artwork, bool Playing);

/// <summary>İsteğe bağlı özel görev çubuğu: açık pencereler, canlı önizleme, medya ve saat.</summary>
internal sealed class TaskbarWindow : Window
{
    private static readonly Brush Fill = Freeze(new SolidColorBrush(Color.FromArgb(0xF2, 0, 0, 0)));
    private static readonly Brush Line = Freeze(new SolidColorBrush(Color.FromRgb(0x26, 0x28, 0x2E)));
    private static readonly Brush Hover = Freeze(new SolidColorBrush(Color.FromRgb(0x22, 0x24, 0x2A)));
    private static readonly Brush Mint = Freeze(new SolidColorBrush(Color.FromRgb(0x6F, 0xDD, 0xC0)));
    private static readonly Brush Muted = Freeze(new SolidColorBrush(Color.FromRgb(0x9A, 0x9E, 0xA8)));

    private readonly SettingsHost host;
    private readonly Func<TaskbarMedia?> media;
    private readonly Action togglePlay;
    private readonly string screenName;
    private readonly Border shell = new();
    private readonly StackPanel row = new();
    private readonly StackPanel apps = new();
    private readonly TextBlock clock = new() { Foreground = Brushes.White, FontWeight = FontWeights.SemiBold, TextAlignment = TextAlignment.Center };
    private readonly StackPanel mediaSlot = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly Ellipse mediaArt = new() { Width = 26, Height = 26, Stroke = Mint, StrokeThickness = 1.4, Margin = new Thickness(4, 2, 4, 2) };
    private readonly Path mediaGlyph = new() { Width = 10, Height = 10, Stretch = Stretch.Uniform, Stroke = Brushes.Black, StrokeThickness = 1.8 };
    internal Button MediaButton { get; } = new() { Template = Bare(), Cursor = Cursors.Hand, Margin = new Thickness(2) };
    private TaskbarMedia? displayedMedia;
    private readonly DispatcherTimer refresh = new() { Interval = TimeSpan.FromMilliseconds(900) };
    private readonly ScaleTransform scale = new(1, 1);
    private PreviewWindow? preview;
    private DispatcherTimer? previewDelay;
    private IntPtr handle;
    private bool appBar;
    private string? lastSignature;
    private readonly Dictionary<IntPtr, (Button Button, int Count)> appTargets = new();
    private ContextMenu? windowChooser;
    internal bool Offscreen { get; init; }

    internal TaskbarWindow(SettingsHost host, Screen screen, Func<TaskbarMedia?> media, Action togglePlay)
    {
        this.host = host;
        this.media = media;
        this.togglePlay = togglePlay;
        screenName = screen.DeviceName;
        Title = "Kiyan Görev Çubuğu";
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.WidthAndHeight;
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
        MediaButton.Content = new Grid
        {
            Width = 28, Height = 28,
            Children = { new Ellipse { Fill = Mint }, mediaGlyph }
        };
        MediaButton.Click += (_, _) => { if (displayedMedia is not null) this.togglePlay(); };
        mediaSlot.Children.Add(mediaArt);
        mediaSlot.Children.Add(MediaButton);
        shell.Child = row;
        shell.Background = Fill;
        shell.BorderBrush = Line;
        shell.BorderThickness = new Thickness(1);
        shell.LayoutTransform = scale;
        Content = shell;
        refresh.Tick += (_, _) => Refresh();
        SourceInitialized += (_, _) =>
        {
            handle = new WindowInteropHelper(this).Handle;
            int style = GetWindowLongW(handle, -20);
            SetWindowLongW(handle, -20, style | 0x80 | 0x08000000);
        };
        Loaded += (_, _) => { Apply(); refresh.Start(); };
        Closed += (_, _) => { refresh.Stop(); CloseChooser(); previewDelay?.Stop(); preview?.Close(); RemoveAppBar(); };
        SizeChanged += (_, _) => Place();
    }

    internal void Apply()
    {
        var p = host.Preferences;
        bool vertical = p.TaskbarEdge != DockEdge.Bottom;
        scale.ScaleX = scale.ScaleY = p.TaskbarScale / 100.0;
        row.Orientation = apps.Orientation = mediaSlot.Orientation = vertical ? Orientation.Vertical : Orientation.Horizontal;
        shell.Padding = vertical ? new Thickness(6, 10, 6, 10) : new Thickness(10, 6, 10, 6);
        shell.CornerRadius = p.TaskbarFloating ? new CornerRadius(22) : p.TaskbarEdge switch
        {
            DockEdge.Left => new CornerRadius(0, 22, 22, 0),
            DockEdge.Right => new CornerRadius(22, 0, 0, 22),
            _ => new CornerRadius(22, 22, 0, 0)
        };
        shell.BorderThickness = p.TaskbarFloating ? new Thickness(1) : p.TaskbarEdge switch
        {
            DockEdge.Left => new Thickness(0, 1, 1, 1), DockEdge.Right => new Thickness(1, 1, 0, 1), _ => new Thickness(1, 1, 1, 0)
        };
        row.Children.Clear();
        row.Children.Add(StartButton());
        row.Children.Add(Separator(vertical));
        row.Children.Add(apps);
        row.Children.Add(Separator(vertical));
        row.Children.Add(mediaSlot);
        clock.FontSize = vertical ? 11 : 12;
        clock.Margin = vertical ? new Thickness(0, 6, 0, 0) : new Thickness(8, 0, 4, 0);
        clock.VerticalAlignment = VerticalAlignment.Center;
        row.Children.Add(clock);
        lastSignature = null;
        Refresh();
        if (handle == IntPtr.Zero && !Offscreen) handle = new WindowInteropHelper(this).EnsureHandle();
        Log($"apply reserve={p.TaskbarReserve} offscreen={Offscreen} handle={handle}");
        if (p.TaskbarReserve && !Offscreen) EnsureAppBar(); else RemoveAppBar();
        Place();
    }

    private void Refresh()
    {
        var p = host.Preferences;
        var screen = Screen.AllScreens.FirstOrDefault(s => s.DeviceName == screenName);
        if (screen is null || !Offscreen && p.TaskbarHideFullscreen && handle != IntPtr.Zero && Native.HasFullscreen(handle, screen))
        {
            previewDelay?.Stop();
            preview?.Close();
            preview = null;
            CloseChooser();
            if (screen is null) RemoveAppBar();
            if (IsVisible) Hide();
            return;
        }
        if (!IsVisible && !Offscreen)
        {
            if (p.TaskbarReserve && !appBar) EnsureAppBar();
            Show();
            Place();
        }
        var now = DateTime.Now;
        bool vertical = p.TaskbarEdge != DockEdge.Bottom;
        string hour = p.Clock24 ? "HH" : "h";
        clock.Text = vertical ? now.ToString(hour + "\nmm", CultureInfo.InvariantCulture) : now.ToString(hour + ":mm", CultureInfo.InvariantCulture) + "\n" + now.ToString("d.MM", CultureInfo.InvariantCulture);
        UpdateMedia(p.TaskbarMedia);
        if (windowChooser is { IsOpen: true }) return;
        var windows = TopWindows(p.TaskbarAllScreens ? screen : null);
        IntPtr foreground = Native.Foreground;
        string signature = string.Join("|", windows.Select(w => $"{w.Handle}/{w.ProcessId}" + (w.Handle == foreground ? "*" : "")));
        if (signature == lastSignature)
        {
            // Sekme veya belge adı değiştiğinde düğmenin odağını ve açık önizlemeyi koru.
            foreach (var window in windows)
                if (appTargets.TryGetValue(window.Handle, out var entry)
                    && UpdateCaption(entry.Button, window, entry.Count, p.TaskbarPreviews))
                    preview?.UpdateCaption(window.Handle, window.Title);
            return;
        }
        lastSignature = signature;
        previewDelay?.Stop();
        preview?.Close();
        preview = null;
        appTargets.Clear();
        apps.Children.Clear();
        foreach (var group in windows.GroupBy(w => w.Process))
            apps.Children.Add(AppButton(group.ToList(), foreground, vertical));
    }

    // Windows odak değişince pencereleri yeniden sıralar. Grupta ilerlerken
    // geçici düğme sayacı yerine pencere tanıtıcılarının sabit sırasını kullan.
    internal static OpenWindow GroupTarget(List<OpenWindow> group, IntPtr foreground)
    {
        if (group.Count == 1 || !group.Any(item => item.Handle == foreground)) return group[0];
        var ordered = group.OrderBy(item => item.Handle.ToInt64()).ToArray();
        int current = Array.FindIndex(ordered, item => item.Handle == foreground);
        return ordered[(current + 1) % ordered.Length];
    }

    private void CloseChooser()
    {
        if (windowChooser is { } menu) menu.IsOpen = false;
        windowChooser = null;
    }

    internal static void PopulateChooser(ContextMenu menu, IEnumerable<OpenWindow> windows,
        IntPtr foreground, Action<OpenWindow> activate)
    {
        menu.Items.Clear();
        foreach (var window in windows.OrderBy(item => item.Handle.ToInt64()))
        {
            var title = new TextBlock { Text = window.Title, MaxWidth = 420, TextTrimming = TextTrimming.CharacterEllipsis };
            var item = new MenuItem { Header = title, ToolTip = window.Title, IsChecked = window.Handle == foreground };
            AutomationProperties.SetName(item, window.Title);
            item.Click += (_, _) => activate(window);
            menu.Items.Add(item);
        }
    }

    internal static bool UpdateCaption(Button button, OpenWindow window, int count, bool previews)
    {
        if (button.Tag is OpenWindow previous && previous.Title == window.Title && previous.Handle == window.Handle) return false;
        button.Tag = window;
        string label = count > 1 ? $"{window.Title} (+{count - 1})" : window.Title;
        button.ToolTip = previews ? null : label;
        AutomationProperties.SetName(button, label);
        return true;
    }

    private FrameworkElement AppButton(List<OpenWindow> group, IntPtr foreground, bool vertical)
    {
        bool active = group.Any(item => item.Handle == foreground);
        var first = GroupTarget(group, foreground);
        var image = new Image { Source = first.Icon, Width = 24, Height = 24, RenderTransformOrigin = new Point(.5, .5) };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
        var zoom = new ScaleTransform(1, 1);
        image.RenderTransform = zoom;
        var dot = new Border
        {
            Width = vertical ? 3 : (active ? 14 : 5), Height = vertical ? (active ? 14 : 5) : 3, CornerRadius = new CornerRadius(1.5),
            Background = active ? Mint : Muted,
            HorizontalAlignment = vertical ? (host.Preferences.TaskbarEdge == DockEdge.Left ? HorizontalAlignment.Left : HorizontalAlignment.Right) : HorizontalAlignment.Center,
            VerticalAlignment = vertical ? VerticalAlignment.Center : VerticalAlignment.Bottom
        };
        var cell = new Grid { Width = 40, Height = 40, Background = Brushes.Transparent };
        var plate = new Border { CornerRadius = new CornerRadius(9), Background = active ? Hover : Brushes.Transparent, Margin = new Thickness(2) };
        cell.Children.Add(plate);
        cell.Children.Add(image);
        cell.Children.Add(dot);
        var button = new Button { Content = cell, Template = Bare(), Cursor = Cursors.Hand, Margin = new Thickness(1) };
        appTargets[first.Handle] = (button, group.Count);
        UpdateCaption(button, first, group.Count, host.Preferences.TaskbarPreviews);
        if (group.Count > 1)
        {
            var menu = new ContextMenu();
            button.ContextMenu = menu;
            AutomationProperties.SetHelpText(button, Loc.T("Pencere seçmek için sağ tıkla"));
            button.ContextMenuOpening += (_, e) =>
            {
                previewDelay?.Stop();
                preview?.Close();
                preview = null;
                var screen = Screen.FromHandle(handle);
                var available = TopWindows(host.Preferences.TaskbarAllScreens ? screen : null)
                    .Where(item => item.Process == first.Process);
                PopulateChooser(menu, available, Native.Foreground, selected =>
                {
                    if (!IsVisible || !IsWindowVisible(selected.Handle)) return;
                    GetWindowThreadProcessId(selected.Handle, out uint pid);
                    if (selected.ProcessId != pid) return;
                    if (IsIconic(selected.Handle)) ShowWindow(selected.Handle, 9);
                    SetForegroundWindow(selected.Handle);
                    lastSignature = null;
                });
                if (menu.Items.Count == 0) { e.Handled = true; return; }
                windowChooser = menu;
            };
            menu.Closed += (_, _) => { if (windowChooser == menu) windowChooser = null; };
        }
        button.MouseEnter += (_, _) =>
        {
            plate.Background = Hover;
            if (host.Preferences.TaskbarMagnify && SystemParameters.ClientAreaAnimation)
            {
                var grow = new DoubleAnimation(1.22, TimeSpan.FromMilliseconds(120));
                zoom.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
                zoom.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
            }
            SchedulePreview(button);
        };
        button.MouseLeave += (_, _) =>
        {
            plate.Background = active ? Hover : Brushes.Transparent;
            var shrink = host.Preferences.TaskbarMagnify && SystemParameters.ClientAreaAnimation
                ? new DoubleAnimation(1, TimeSpan.FromMilliseconds(120)) : null;
            zoom.BeginAnimation(ScaleTransform.ScaleXProperty, shrink);
            zoom.BeginAnimation(ScaleTransform.ScaleYProperty, shrink);
            previewDelay?.Stop();
            preview?.Close();
            preview = null;
        };
        button.Click += (_, _) =>
        {
            preview?.Close();
            preview = null;
            var target = GroupTarget(group, Native.Foreground).Handle;
            if (target == Native.Foreground && !IsIconic(target) && group.Count == 1) ShowWindow(target, 6);
            else
            {
                if (IsIconic(target)) ShowWindow(target, 9);
                SetForegroundWindow(target);
            }
            lastSignature = null;
        };
        return button;
    }

    private void SchedulePreview(FrameworkElement anchor)
    {
        if (!host.Preferences.TaskbarPreviews) return;
        previewDelay?.Stop();
        previewDelay = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
        previewDelay.Tick += (_, _) =>
        {
            previewDelay?.Stop();
            if (anchor.Tag is not OpenWindow window || !anchor.IsMouseOver || !anchor.IsVisible || PresentationSource.FromVisual(anchor) is null) return;
            preview?.Close();
            preview = new PreviewWindow(window.Handle, window.Title);
            var bounds = new Rect(anchor.PointToScreen(new Point()), anchor.PointToScreen(new Point(anchor.ActualWidth, anchor.ActualHeight)));
            preview.ShowNear(bounds, Screen.FromHandle(handle).WorkingArea, host.Preferences.TaskbarEdge, Native.DpiScale(handle));
        };
        previewDelay.Start();
    }

    internal void UpdateMedia(bool enabled)
    {
        var state = enabled ? media() : null;
        if (state == displayedMedia && mediaSlot.Visibility == (state is null ? Visibility.Collapsed : Visibility.Visible)) return;
        var previous = displayedMedia;
        displayedMedia = state;
        mediaSlot.Visibility = state is null ? Visibility.Collapsed : Visibility.Visible;
        MediaButton.ToolTip = state?.Title;
        AutomationProperties.SetHelpText(MediaButton, state?.Title ?? "");
        if (state is null)
        {
            mediaArt.Fill = null;
            AutomationProperties.SetName(MediaButton, "");
            return;
        }
        if (previous is null || previous.Artwork != state.Artwork)
            mediaArt.Fill = state.Artwork is null ? Hover : new ImageBrush(state.Artwork) { Stretch = Stretch.UniformToFill };
        if (previous?.Playing == state.Playing) return;
        mediaGlyph.Data = Glyphs.Parse(state.Playing ? Glyphs.Pause : Glyphs.Play);
        mediaGlyph.Fill = state.Playing ? null : Brushes.Black;
        AutomationProperties.SetName(MediaButton, Loc.T(state.Playing ? "Duraklat" : "Oynat"));
    }

    private FrameworkElement StartButton()
    {
        var logo = new Grid { Width = 18, Height = 18 };
        foreach (var (x, y) in new[] { (0, 0), (10, 0), (0, 10), (10, 10) })
            logo.Children.Add(new Rectangle { Width = 8, Height = 8, Fill = new SolidColorBrush(Color.FromRgb(0x4C, 0xB3, 0xFF)), RadiusX = 1, RadiusY = 1,
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(x, y, 0, 0) });
        var cell = new Grid { Width = 40, Height = 40, Background = Brushes.Transparent, Children = { logo } };
        var button = new Button { Content = cell, Template = Bare(), Cursor = Cursors.Hand, ToolTip = Loc.T("Başlat") };
        AutomationProperties.SetName(button, Loc.T("Başlat menüsü"));
        button.Click += (_, _) => { keybd_event(0x5B, 0, 0, UIntPtr.Zero); keybd_event(0x5B, 0, 2, UIntPtr.Zero); };
        return button;
    }

    private static FrameworkElement Separator(bool vertical) => new Border
    {
        Width = vertical ? 22 : 1, Height = vertical ? 1 : 22, Background = Line, Margin = vertical ? new Thickness(0, 6, 0, 6) : new Thickness(6, 0, 6, 0)
    };

    // ---------- Yerleşim ----------

    private void Place()
    {
        if (handle == IntPtr.Zero || Offscreen) return;
        var screen = Screen.AllScreens.FirstOrDefault(s => s.DeviceName == screenName);
        if (screen is null) return;
        var p = host.Preferences;
        double dpi = Native.DpiScale(handle);
        int width = (int)Math.Round(ActualWidth * dpi), height = (int)Math.Round(ActualHeight * dpi);
        int gap = p.TaskbarFloating ? (int)Math.Round(8 * dpi) : 0;
        var area = appBar ? reserved : screen.WorkingArea;
        int x, y;
        switch (p.TaskbarEdge)
        {
            case DockEdge.Left: x = area.Left + gap; y = area.Top + (area.Height - height) / 2; break;
            case DockEdge.Right: x = area.Right - width - gap; y = area.Top + (area.Height - height) / 2; break;
            default: x = area.Left + (area.Width - width) / 2; y = area.Bottom - height - gap; break;
        }
        SetWindowPos(handle, new IntPtr(-1), x, y, 0, 0, 0x0001 | 0x0010);
    }

    private System.Drawing.Rectangle reserved;

    private void EnsureAppBar()
    {
        if (handle == IntPtr.Zero) return;
        var screen = Screen.AllScreens.FirstOrDefault(s => s.DeviceName == screenName);
        if (screen is null) return;
        var p = host.Preferences;
        double dpi = Native.DpiScale(handle);
        int thickness = (int)Math.Round((56 * p.TaskbarScale / 100.0 + (p.TaskbarFloating ? 16 : 0)) * dpi);
        var data = new AppBarData { cbSize = Marshal.SizeOf<AppBarData>(), hWnd = handle, uCallbackMessage = 0x8000 + 77 };
        if (!appBar) { SHAppBarMessage(0, ref data); appBar = true; }
        uint edge = p.TaskbarEdge switch { DockEdge.Left => 0u, DockEdge.Right => 2u, _ => 3u };
        var b = screen.Bounds;
        data.uEdge = edge;
        data.rc = edge switch
        {
            0 => new RectI(b.Left, b.Top, b.Left + thickness, b.Bottom),
            2 => new RectI(b.Right - thickness, b.Top, b.Right, b.Bottom),
            _ => new RectI(b.Left, b.Bottom - thickness, b.Right, b.Bottom)
        };
        SHAppBarMessage(2, ref data);
        switch (edge)
        {
            case 0: data.rc.Right = data.rc.Left + thickness; break;
            case 2: data.rc.Left = data.rc.Right - thickness; break;
            default: data.rc.Top = data.rc.Bottom - thickness; break;
        }
        var set = SHAppBarMessage(3, ref data);
        Log($"appbar edge={edge} rc={data.rc.Left},{data.rc.Top},{data.rc.Right},{data.rc.Bottom} set={set} size={data.cbSize}");
        reserved = System.Drawing.Rectangle.FromLTRB(data.rc.Left, data.rc.Top, data.rc.Right, data.rc.Bottom);
    }

    private static void Log(string line)
    {
        if (Environment.GetEnvironmentVariable("KIYAN_APPBAR_LOG") is { Length: > 0 } log)
            System.IO.File.AppendAllText(log, line + Environment.NewLine);
    }

    private void RemoveAppBar()
    {
        if (!appBar || handle == IntPtr.Zero) return;
        var data = new AppBarData { cbSize = Marshal.SizeOf<AppBarData>(), hWnd = handle };
        SHAppBarMessage(1, ref data);
        appBar = false;
    }

    // ---------- Açık pencereler ----------

    internal sealed record OpenWindow(IntPtr Handle, string Title, string Process, ImageSource? Icon, uint ProcessId = 0);

    internal static List<OpenWindow> TopWindows(Screen? only = null)
    {
        var list = new List<OpenWindow>();
        uint own = (uint)Environment.ProcessId;
        EnumWindows((window, _) =>
        {
            if (!IsWindowVisible(window) || GetWindow(window, 4) != IntPtr.Zero) return true;
            int ex = GetWindowLongW(window, -20);
            if ((ex & 0x80) != 0 && (ex & 0x40000) == 0) return true;
            if (DwmGetWindowAttribute(window, 14, out int cloaked, sizeof(int)) == 0 && cloaked != 0) return true;
            int length = GetWindowTextLengthW(window);
            if (length == 0) return true;
            GetWindowThreadProcessId(window, out uint process);
            if (process == own) return true;
            var title = new StringBuilder(length + 1);
            GetWindowTextW(window, title, title.Capacity);
            if (only is not null && Screen.FromHandle(window).DeviceName != only.DeviceName) return true;
            string path = ProcessPath(process);
            if (path.EndsWith("TextInputHost.exe", StringComparison.OrdinalIgnoreCase)) return true;
            list.Add(new(window, title.ToString(), path.Length > 0 ? path : "pid:" + process, WindowIcon(window, path), process));
            return true;
        }, IntPtr.Zero);
        return list;
    }

    private static readonly Dictionary<IntPtr, ImageSource?> IconCache = new();

    private static ImageSource? WindowIcon(IntPtr window, string path)
    {
        if (path.Length > 0 && !path.EndsWith("ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase) && AppIcons.For(path) is { } fromFile)
            return fromFile;
        if (IconCache.TryGetValue(window, out var cached)) return cached;
        IntPtr icon = IntPtr.Zero;
        SendMessageTimeoutW(window, 0x7F, (IntPtr)1, IntPtr.Zero, 2, 80, out icon);
        if (icon == IntPtr.Zero) SendMessageTimeoutW(window, 0x7F, (IntPtr)2, IntPtr.Zero, 2, 80, out icon);
        if (icon == IntPtr.Zero) icon = GetClassLongPtrW(window, -14);
        ImageSource? image = null;
        if (icon != IntPtr.Zero)
        {
            try
            {
                var source = Imaging.CreateBitmapSourceFromHIcon(icon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                source.Freeze();
                image = source;
            }
            catch (Exception error) when (error is COMException or ArgumentException or InvalidOperationException) { }
        }
        IconCache[window] = image;
        return image;
    }

    private static string ProcessPath(uint process)
    {
        IntPtr opened = OpenProcess(0x1000, false, process);
        if (opened == IntPtr.Zero) return "";
        try
        {
            var buffer = new StringBuilder(1024);
            int size = buffer.Capacity;
            return QueryFullProcessImageNameW(opened, 0, buffer, ref size) ? buffer.ToString() : "";
        }
        finally { CloseHandle(opened); }
    }

    private static ControlTemplate Bare()
    {
        var template = new ControlTemplate(typeof(Button));
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.BackgroundProperty, Brushes.Transparent);
        border.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
        template.VisualTree = border;
        return template;
    }

    private static Brush Freeze(Brush brush) { brush.Freeze(); return brush; }

    [StructLayout(LayoutKind.Sequential)] private struct RectI { public int Left, Top, Right, Bottom; public RectI(int l, int t, int r, int b) { Left = l; Top = t; Right = r; Bottom = b; } }
    [StructLayout(LayoutKind.Sequential)]
    private struct AppBarData { public int cbSize; public IntPtr hWnd; public uint uCallbackMessage; public uint uEdge; public RectI rc; public IntPtr lParam; }

    private delegate bool EnumProc(IntPtr window, IntPtr parameter);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc proc, IntPtr parameter);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr window, uint command);
    [DllImport("user32.dll")] private static extern int GetWindowLongW(IntPtr window, int index);
    [DllImport("user32.dll")] private static extern int SetWindowLongW(IntPtr window, int index, int value);
    [DllImport("user32.dll")] private static extern int GetWindowTextLengthW(IntPtr window);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowTextW(IntPtr window, StringBuilder text, int count);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr window, int command);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] private static extern IntPtr GetClassLongPtrW(IntPtr window, int index);
    [DllImport("user32.dll")] private static extern IntPtr SendMessageTimeoutW(IntPtr window, uint message, IntPtr w, IntPtr l, uint flags, uint timeout, out IntPtr result);
    [DllImport("user32.dll")] private static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out int value, int size);
    [DllImport("shell32.dll")] private static extern IntPtr SHAppBarMessage(uint message, ref AppBarData data);
    [DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(uint access, bool inherit, uint process);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern bool QueryFullProcessImageNameW(IntPtr process, int flags, StringBuilder name, ref int size);
}

/// <summary>Görev çubuğu simgesinin üzerinde DWM ile canlı pencere küçük resmi.</summary>
internal sealed class PreviewWindow : Window
{
    private readonly IntPtr target;
    private IntPtr thumbnail;
    private const double ThumbWidth = 240, ThumbHeight = 150;

    internal PreviewWindow(IntPtr target, string title)
    {
        this.target = target;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = false;
        Background = new SolidColorBrush(Color.FromRgb(0x10, 0x11, 0x14));
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        ResizeMode = ResizeMode.NoResize;
        Width = ThumbWidth + 16; Height = ThumbHeight + 40;
        Content = new TextBlock { Text = title, Foreground = Brushes.White, FontSize = 12, Margin = new Thickness(10, 8, 10, 0), TextTrimming = TextTrimming.CharacterEllipsis };
        SourceInitialized += (_, _) =>
        {
            var own = new WindowInteropHelper(this).Handle;
            int style = GetWindowLongW(own, -20);
            SetWindowLongW(own, -20, style | 0x80 | 0x08000000);
            int round = 2;
            DwmSetWindowAttribute(own, 33, ref round, sizeof(int));
        };
        Closed += (_, _) => { if (thumbnail != IntPtr.Zero) DwmUnregisterThumbnail(thumbnail); };
    }

    internal void UpdateCaption(IntPtr window, string title)
    {
        if (target == window && Content is TextBlock label) label.Text = title;
    }

    internal void ShowNear(Rect anchor, System.Drawing.Rectangle work, DockEdge edge, double dpi)
    {
        WindowStartupLocation = WindowStartupLocation.Manual;
        var handle = new WindowInteropHelper(this).EnsureHandle();
        Native.PlaceAdjacent(handle, work, anchor, edge, Width, Height, dpi, 12);
        if (DwmRegisterThumbnail(handle, target, out thumbnail) == 0)
        {
            var props = new ThumbProps
            {
                dwFlags = 0x1 | 0x8 | 0x10 | 0x4,
                rcDestination = new RectI((int)(8 * dpi), (int)(32 * dpi), (int)((8 + ThumbWidth) * dpi), (int)((32 + ThumbHeight) * dpi)),
                opacity = 255, fVisible = true, fSourceClientAreaOnly = false
            };
            DwmUpdateThumbnailProperties(thumbnail, ref props);
        }
        Show();
    }

    [StructLayout(LayoutKind.Sequential)] private struct RectI { public int Left, Top, Right, Bottom; public RectI(int l, int t, int r, int b) { Left = l; Top = t; Right = r; Bottom = b; } }
    [StructLayout(LayoutKind.Sequential)]
    private struct ThumbProps
    {
        public int dwFlags; public RectI rcDestination; public RectI rcSource; public byte opacity;
        [MarshalAs(UnmanagedType.Bool)] public bool fVisible; [MarshalAs(UnmanagedType.Bool)] public bool fSourceClientAreaOnly;
    }
    [DllImport("dwmapi.dll")] private static extern int DwmRegisterThumbnail(IntPtr destination, IntPtr source, out IntPtr thumbnail);
    [DllImport("dwmapi.dll")] private static extern int DwmUnregisterThumbnail(IntPtr thumbnail);
    [DllImport("dwmapi.dll")] private static extern int DwmUpdateThumbnailProperties(IntPtr thumbnail, ref ThumbProps properties);
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
    [DllImport("user32.dll")] private static extern int GetWindowLongW(IntPtr window, int index);
    [DllImport("user32.dll")] private static extern int SetWindowLongW(IntPtr window, int index, int value);
}
