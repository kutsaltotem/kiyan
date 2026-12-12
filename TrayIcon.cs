using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Kiyan;

/// <summary>Bildirim alanındaki Kiyan simgesi ve koyu, yuvarlatılmış sağ tık menüsü.</summary>
internal sealed class TrayIcon : IDisposable
{
    private readonly NotifyIcon icon;
    private readonly ContextMenuStrip menu;
    private readonly CapsuleWindow window;

    internal TrayIcon(CapsuleWindow window)
    {
        this.window = window;
        menu = new ContextMenuStrip
        {
            Renderer = new DarkRenderer(),
            ShowImageMargin = false,
            ShowCheckMargin = true,
            Font = new Font("Segoe UI Variable Text", 9.5f, System.Drawing.FontStyle.Regular, GraphicsUnit.Point),
            BackColor = DarkRenderer.Back,
            ForeColor = DarkRenderer.Ink,
            Padding = new Padding(4, 6, 4, 6)
        };
        menu.Opening += (_, _) => Build();
        menu.HandleCreated += (_, _) => Round(menu.Handle);
        int size = SystemInformation.SmallIconSize.Width;
        icon = new NotifyIcon
        {
            Icon = AppIdentity.TrayIcon(size <= 16 ? 16 : size <= 20 ? 20 : size <= 24 ? 24 : 32),
            Text = "Kiyan",
            ContextMenuStrip = menu,
            Visible = true
        };
        icon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left) window.Dispatcher.BeginInvoke(new Action(() => window.OpenSettings()));
        };
    }

    internal void Hint(string title, string text) => icon.ShowBalloonTip(4000, title, text, ToolTipIcon.None);

    private void Build()
    {
        while (menu.Items.Count > 0)
        {
            var item = menu.Items[0];
            menu.Items.RemoveAt(0);
            item.Dispose();
        }
        var p = window.Preferences;
        string chord = OverlayHotkey.Describe(p.HotkeyModifiers, p.HotkeyKey);
        Add(Loc.T("Kiyan Ayarları"), () => window.OpenSettings(), bold: true);
        Add((window.OverlayHidden ? Loc.T("Kiyan'ı göster") : Loc.T("Kiyan'ı gizle")) + (p.VisibilityHotkey ? $"  ({chord})" : ""),
            window.ToggleOverlayVisibility);
        Add(Loc.T("Adayı açık kilitle"), window.ToggleLockOpen, check: window.LockedOpen);
        Add(Loc.T("Kamera aynası"), window.ToggleMirror, check: window.MirrorOpen);
        menu.Items.Add(new ToolStripSeparator());
        Add(window.MediaPlaying ? Loc.T("Medyayı duraklat") : Loc.T("Medyayı oynat"), () => window.SendMedia(MediaAction.Toggle), enabled: window.MediaAvailable);
        Add(Loc.T("Sonraki parça"), () => window.SendMedia(MediaAction.Next), enabled: window.MediaAvailable);
        Add(Loc.T("Önceki parça"), () => window.SendMedia(MediaAction.Previous), enabled: window.MediaAvailable);
        var muted = window.MicrophoneMuted;
        Add(muted == true ? Loc.T("Mikrofonu aç") : Loc.T("Mikrofonu sessize al"), () => window.SetMicrophoneMuted(muted != true),
            enabled: muted is not null);
        menu.Items.Add(new ToolStripSeparator());
        var displays = new ToolStripMenuItem(Loc.T("Ekran")) { ForeColor = DarkRenderer.Ink };
        int number = 1;
        foreach (var screen in Screen.AllScreens)
        {
            var screenRef = screen;
            string label = $"{Loc.T("Ekran")} {number++}" + (screen.Primary ? $" ({Loc.T("Birincil")})" : "")
                + $" · {screen.Bounds.Width} × {screen.Bounds.Height}";
            var item = new ToolStripMenuItem(label) { Checked = screen.DeviceName == window.CurrentDisplay, ForeColor = DarkRenderer.Ink };
            item.Click += (_, _) => window.Dispatcher.BeginInvoke(new Action(() =>
                window.SetPreferences(window.Preferences with { Monitor = screenRef.DeviceName })));
            displays.DropDownItems.Add(item);
        }
        AddBrightness();
        displays.DropDown.BackColor = DarkRenderer.Back;
        displays.DropDown.HandleCreated += (_, _) => Round(displays.DropDown.Handle);
        menu.Items.Add(displays);
        foreach (var drive in CapsuleWindow.RemovableDrives())
        {
            string name = drive.Root.TrimEnd('\\');
            Add(Loc.T("Güvenli çıkar") + $" · {name} {drive.Label.Replace("&", "&&")}", () => window.EjectDrive(drive));
        }
        Add(Loc.T("Windows başlangıcında çalıştır"), () => window.SetStartup(!Startup.IsEnabled()), check: Startup.IsEnabled());
        if (!Installer.RunningInstalled)
            Add(Loc.T("Başlat menüsüne ve masaüstüne kur…"), window.InstallApp);
        Add(Loc.T("Tanıtımı tekrarla"), () => window.SetPreferences(window.Preferences with { WelcomeShown = false }));
        menu.Items.Add(new ToolStripSeparator());
        Add(Loc.T("Kiyan'dan çık"), () => { AppLog.Info("Tepsi menüsünden çıkıldı"); window.Close(); });
    }

    private async void AddBrightness()
    {
        var catalog = MonitorBrightness.Catalog;
        var request = catalog.GetAsync();
        ToolStripMenuItem? placeholder = null;
        if (!request.IsCompleted)
        {
            placeholder = new ToolStripMenuItem(Loc.T("Ekranlar okunuyor…")) { Enabled = false };
            menu.Items.Add(placeholder);
        }
        var monitors = await request;
        if (menu.IsDisposed || placeholder is { IsDisposed: true }) return;
        if (!catalog.IsCurrent(request)) { placeholder?.Dispose(); return; }
        int index = placeholder is null ? menu.Items.Count : menu.Items.IndexOf(placeholder);
        if (index < 0) return;
        placeholder?.Dispose();
        foreach (var monitor in monitors)
        {
            var brightness = new ToolStripMenuItem(Loc.T("Parlaklık") + " · " + monitor.Name) { ForeColor = DarkRenderer.Ink };
            foreach (int level in new[] { 10, 25, 50, 75, 100 })
            {
                var item = new ToolStripMenuItem($"%{level}") { Checked = Math.Abs(monitor.Percent - level) < 3, ForeColor = DarkRenderer.Ink };
                var chosen = monitor;
                item.Click += (_, _) => window.Dispatcher.BeginInvoke(new Action(async () =>
                    await window.SetMonitorBrightnessAsync(chosen, level)));
                brightness.DropDownItems.Add(item);
            }
            brightness.DropDown.BackColor = DarkRenderer.Back;
            brightness.DropDown.HandleCreated += (_, _) => Round(brightness.DropDown.Handle);
            menu.Items.Insert(index++, brightness);
        }
    }

    private void Add(string text, Action click, bool check = false, bool enabled = true, bool bold = false)
    {
        var item = new ToolStripMenuItem(text) { Checked = check, Enabled = enabled, ForeColor = DarkRenderer.Ink, Padding = new Padding(2, 3, 2, 3) };
        if (bold) item.Font = new Font(menu.Font, System.Drawing.FontStyle.Bold);
        item.Click += (_, _) => window.Dispatcher.BeginInvoke(click);
        menu.Items.Add(item);
    }

    private static void Round(IntPtr handle)
    {
        int round = 2;
        DwmSetWindowAttribute(handle, 33, ref round, sizeof(int));
        int dark = 1;
        DwmSetWindowAttribute(handle, 20, ref dark, sizeof(int));
    }

    public void Dispose()
    {
        icon.Visible = false;
        icon.Icon?.Dispose();
        icon.Dispose();
        menu.Dispose();
    }

    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

    private sealed class DarkRenderer : ToolStripProfessionalRenderer
    {
        internal static readonly Color Back = Color.FromArgb(0x1C, 0x1D, 0x22);
        internal static readonly Color Ink = Color.FromArgb(0xF3, 0xF4, 0xF6);
        private static readonly Color Muted = Color.FromArgb(0x7A, 0x7E, 0x88);
        private static readonly Color Hover = Color.FromArgb(0x2C, 0x2F, 0x38);
        private static readonly Color Line = Color.FromArgb(0x33, 0x36, 0x3E);
        private static readonly Color Accent = Color.FromArgb(0x6F, 0xDD, 0xC0);

        internal DarkRenderer() : base(new Colors()) { RoundedEdges = false; }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) => e.Graphics.Clear(Back);
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) { }
        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected || !e.Item.Enabled) return;
            var bounds = new Rectangle(2, 0, e.Item.Width - 4, e.Item.Height);
            using var brush = new SolidBrush(Hover);
            using var path = RoundedRect(bounds, 5);
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            e.Graphics.FillPath(brush, path);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? Ink : Muted;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = Muted;
            base.OnRenderArrow(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var r = e.ImageRectangle;
            using var pen = new Pen(Accent, 1.8f) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round };
            g.DrawLines(pen, new PointF[]
            {
                new(r.Left + r.Width * .2f, r.Top + r.Height * .52f),
                new(r.Left + r.Width * .42f, r.Top + r.Height * .74f),
                new(r.Left + r.Width * .82f, r.Top + r.Height * .28f)
            });
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int y = e.Item.Height / 2;
            using var pen = new Pen(Line);
            e.Graphics.DrawLine(pen, 10, y, e.Item.Width - 10, y);
        }

        private static System.Drawing.Drawing2D.GraphicsPath RoundedRect(Rectangle r, int radius)
        {
            var path = new System.Drawing.Drawing2D.GraphicsPath();
            int d = radius * 2;
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private sealed class Colors : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground => Back;
            public override Color MenuBorder => Back;
            public override Color MenuItemBorder => Color.Transparent;
            public override Color MenuItemSelected => Hover;
            public override Color ImageMarginGradientBegin => Back;
            public override Color ImageMarginGradientMiddle => Back;
            public override Color ImageMarginGradientEnd => Back;
            public override Color CheckBackground => Back;
            public override Color CheckSelectedBackground => Hover;
            public override Color CheckPressedBackground => Hover;
            public override Color SeparatorDark => Line;
            public override Color SeparatorLight => Line;
        }
    }
}
