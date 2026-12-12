using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using Screen = System.Windows.Forms.Screen;

namespace Kiyan;

/// <summary>Kenar çubuklu, kart düzenli ayarlar penceresi.</summary>
internal sealed class SettingsWindow : Window
{
    private static readonly Brush Back = Freeze(Rgb(0x0B, 0x0C, 0x0E));
    private static readonly Brush Side = Freeze(Rgb(0x10, 0x11, 0x14));
    private static readonly Brush CardFill = Freeze(Rgb(0x15, 0x17, 0x1B));
    private static readonly Brush CardLine = Freeze(Rgb(0x24, 0x27, 0x2E));
    private static readonly Brush Ink = Freeze(Rgb(0xF3, 0xF4, 0xF6));
    private static readonly Brush Muted = Freeze(Rgb(0x9A, 0x9E, 0xA8));
    private static readonly Brush Hover = Freeze(Rgb(0x1B, 0x1D, 0x23));
    private static readonly Brush ChipFill = Freeze(Rgb(0x22, 0x25, 0x2C));
    private static readonly Brush Mint = Freeze(Rgb(0x6F, 0xDD, 0xC0));
    private static readonly Brush MintInk = Freeze(Rgb(0x06, 0x28, 0x1F));
    private static readonly Brush Amber = Freeze(Rgb(0xF3, 0xC1, 0x5B));
    private static readonly Brush SelectedFill = Freeze(Rgb(0x2A, 0x2F, 0x3D));

    private readonly SettingsHost host;
    private readonly StackPanel nav = new();
    private readonly StackPanel content = new() { Margin = new Thickness(30, 22, 30, 28) };
    private readonly ScrollViewer scroller;
    private readonly TextBox search;
    private readonly List<Page> pages;
    private string current = "position";

    private sealed record Page(string Id, string Title, string Subtitle, string Icon, Color Tint, Func<IEnumerable<FrameworkElement>> Build);

    internal SettingsWindow(SettingsHost host)
    {
        this.host = host;
        Title = Loc.T("Kiyan Ayarları");
        Width = 900; Height = 640; MinWidth = 720; MinHeight = 460;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = Back;
        Foreground = Ink;
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
        FontSize = 13;
        UseLayoutRounding = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        AppIdentity.Apply(this);

        pages =
        [
            new("position", "Konum ve Yerleşim", "Ekran kenarı konumunu, boştaki görünüm stilini ve konum kaydırmalarını ayarlayın.",
                Glyphs.Pulse, Rgb(0x6F, 0xDD, 0xC0).Color, PositionPage),
            new("monitors", "Ekranlar", "Adanın hangi monitörde duracağını seçin.", Glyphs.Image, Rgb(0x5B, 0xA8, 0xFF).Color, MonitorPage),
            new("interaction", "Etkileşim ve Hareket", "Üzerine gelme, tıklama, otomatik geri çekilme ve bildirim davranışları.",
                Glyphs.Bolt, Rgb(0x8F, 0xA8, 0xFF).Color, InteractionPage),
            new("appearance", "Görünüm ve Temalar", "Renkleri, yüzeyi, vurgu parıltısını ve albüm kapağı yansımasını kişiselleştirin.",
                Glyphs.Palette, Rgb(0xFF, 0x8F, 0xB1).Color, AppearancePage),
            new("tabs", "Ada Sekmeleri", "Sekme gezinme stilini ve medya ilerleme çubuğunun görünümünü seçin.",
                Glyphs.All, Rgb(0x7C, 0xC4, 0xFF).Color, TabsPage),
            new("live", "Canlı Etkinlikler", "Ağ, NVIDIA kaydı, indirmeler, cihazlar ve servis durumunu kapsülde canlı gösterin.",
                Glyphs.Network, Rgb(0xFF, 0x9F, 0x0A).Color, LivePage),
            new("clock", "Saat ve Widget", "Boştaki saat kapsülünün stilini ve müzik çalarken saati ayarlayın.",
                Glyphs.Timer, Rgb(0xF3, 0xC1, 0x5B).Color, ClockPage),
            new("taskbar", "Görev Çubuğu", "İsteğe bağlı Kiyan görev çubuğu: açık pencereler, canlı önizleme, medya ve saat.",
                Glyphs.Pin, Rgb(0x5B, 0xA8, 0xFF).Color, TaskbarPage),
            new("clipboard", "Pano Yöneticisi", "Pano rafının kayıt davranışını ve sınırlarını yönetin.",
                Glyphs.Clipboard, Rgb(0x9B, 0xE2, 0x7A).Color, ClipboardPage),
            new("launch", "Hızlı Başlat", "Genişletilmiş adada tek tıklık uygulama ve klasör yuvaları.",
                Glyphs.Apps, Rgb(0xC4, 0x9B, 0xFF).Color, LaunchPage),
            new("text", "Metin ve Yazı Boyutu", "Adanın metin ve arayüz ölçeğini ayarlayın.", Glyphs.Text, Rgb(0xC4, 0x9B, 0xFF).Color, TextPage),
            new("language", "Dil", "Arayüz dilini seçin.", Glyphs.Keyboard, Rgb(0x5E, 0xE0, 0x8C).Color, LanguagePage),
            new("about", "Hakkında", "Kiyan sürüm bilgisi ve temel özellikler.", Glyphs.Search, Rgb(0xB8, 0xBC, 0xC6).Color, AboutPage)
        ];

        Resources.Add(typeof(ScrollBar), DarkScrollBar());
        var root = new Grid { Background = Back };
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(236) });
        root.ColumnDefinitions.Add(new ColumnDefinition());

        var sidebar = new DockPanel { Background = Side };
        var brand = new Grid { Margin = new Thickness(18, 18, 14, 10) };
        brand.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        brand.ColumnDefinitions.Add(new ColumnDefinition());
        brand.Children.Add(Glyph(Glyphs.Gear, Mint, 18));
        var brandText = new TextBlock { Text = Loc.T("Ayarlar"), FontSize = 17, FontWeight = FontWeights.SemiBold, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(brandText, 1);
        brand.Children.Add(brandText);
        DockPanel.SetDock(brand, Dock.Top);
        sidebar.Children.Add(brand);

        search = new TextBox
        {
            Margin = new Thickness(14, 4, 14, 12), Padding = new Thickness(30, 0, 8, 0), Height = 34, VerticalContentAlignment = VerticalAlignment.Center,
            Background = Hover, Foreground = Ink,
            CaretBrush = Ink, BorderBrush = CardLine, BorderThickness = new Thickness(1), FontSize = 12.5
        };
        search.Template = RoundedTextBox();
        AutomationProperties.SetName(search, Loc.T("Ayar ara"));
        var searchHost = new Grid();
        searchHost.Children.Add(search);
        var glass = Glyph(Glyphs.Search, Muted, 12);
        glass.HorizontalAlignment = HorizontalAlignment.Left;
        glass.Margin = new Thickness(26, 0, 0, 8);
        glass.IsHitTestVisible = false;
        searchHost.Children.Add(glass);
        var hint = new TextBlock { Text = Loc.T("Ayar ara"), Foreground = Muted, FontSize = 12.5, Margin = new Thickness(46, 0, 0, 8), VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
        searchHost.Children.Add(hint);
        search.TextChanged += (_, _) => { hint.Visibility = search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; Render(); };
        DockPanel.SetDock(searchHost, Dock.Top);
        sidebar.Children.Add(searchHost);

        var footer = new TextBlock { Text = $"Kiyan {SettingsHost.Version}", Foreground = Muted, FontSize = 11, Margin = new Thickness(20, 8, 0, 16) };
        DockPanel.SetDock(footer, Dock.Bottom);
        sidebar.Children.Add(footer);
        sidebar.Children.Add(new ScrollViewer { Content = nav, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        root.Children.Add(sidebar);

        var divider = new Border { Width = 1, Background = CardLine, HorizontalAlignment = HorizontalAlignment.Right };
        root.Children.Add(divider);

        scroller = new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        Grid.SetColumn(scroller, 1);
        root.Children.Add(scroller);
        Content = root;

        SourceInitialized += (_, _) =>
        {
            var handle = new WindowInteropHelper(this).Handle;
            int on = 1;
            DwmSetWindowAttribute(handle, 20, ref on, sizeof(int));
            int round = 2;
            DwmSetWindowAttribute(handle, 33, ref round, sizeof(int));
        };
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control) { search.Focus(); e.Handled = true; }
            else if (e.Key == Key.Escape && search.Text.Length > 0) { search.Clear(); e.Handled = true; }
        };
        Render();
    }

    internal void ShowPage(string id)
    {
        if (pages.Any(page => page.Id == id)) { current = id; search.Clear(); Render(); }
    }

    internal void Refresh()
    {
        if (!IsLoaded) return;
        double offset = scroller.VerticalOffset;
        Render();
        scroller.ScrollToVerticalOffset(offset);
    }

    private void Render()
    {
        nav.Children.Clear();
        foreach (var page in pages) nav.Children.Add(NavItem(page));
        content.Children.Clear();
        string query = search.Text.Trim();
        if (query.Length > 0)
        {
            content.Children.Add(Heading(Loc.T("Arama sonuçları"), Loc.Language == UiLanguage.English
                ? $"Settings matching “{search.Text.Trim()}”" : $"“{search.Text.Trim()}” için eşleşen ayarlar"));
            int found = 0;
            foreach (var (title, matches) in SearchCards(query))
            {
                content.Children.Add(new TextBlock { Text = title.ToUpper(Loc.Culture), Foreground = Muted, FontSize = 11, FontWeight = FontWeights.SemiBold, Margin = new Thickness(2, 8, 0, 8) });
                foreach (var card in matches) { content.Children.Add(card); found++; }
            }
            if (found == 0) content.Children.Add(new TextBlock { Text = Loc.T("Eşleşen ayar yok"), Foreground = Muted, Margin = new Thickness(2, 8, 0, 0) });
            return;
        }
        var selected = pages.First(page => page.Id == current);
        content.Children.Add(Heading(Loc.T(selected.Title), Loc.T(selected.Subtitle)));
        foreach (var card in selected.Build()) content.Children.Add(card);
    }

    internal IEnumerable<(string Title, List<FrameworkElement> Cards)> SearchCards(string query)
    {
        var terms = Normalize(query).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        foreach (var page in pages)
        {
            string title = Loc.T(page.Title);
            string section = Normalize($"{page.Title} {title}");
            var matches = page.Build().Where(card =>
            {
                string haystack = $"{section} {Normalize(card.Tag as string ?? "")}";
                return terms.All(haystack.Contains);
            }).ToList();
            if (matches.Count > 0) yield return (title, matches);
        }
    }

    // ---------- Sayfalar ----------

    private IEnumerable<FrameworkElement> PositionPage()
    {
        var p = host.Preferences;
        yield return Card("Sanal Ada Arkadaşı", p.ThinLine || p.Edge is DockEdge.Left or DockEdge.Right
                ? "Adanın kenarında yürüyüp uyuyan küçük bir arkadaş. Yüzen Kapsül veya Ekran Çentiği ile üst/alt kenarda görünür."
                : "Adanın kenarında yürüyüp uyuyan, tıklayınca zıplayan küçük bir masaüstü arkadaşı.",
            Choices(new[] { ("Kapalı", PetKind.None), ("Kedi", PetKind.Cat), ("Köpek", PetKind.Dog), ("Robot", PetKind.Robot), ("Tavşan", PetKind.Bunny) },
                p.Pet, value => host.Update(o => o with { Pet = value })), "evcil hayvan pet kedi köpek");
        // 0 üst, 1 alt, 2 sol, 3 sağ, 4 sol üst köşe, 5 sağ üst köşe (köşeler: üst kenarda en uç yatay konum)
        int place = p.Edge switch
        {
            DockEdge.Top when p.TopOffset <= -100 => 4, DockEdge.Top when p.TopOffset >= 100 => 5,
            DockEdge.Top => 0, DockEdge.Bottom => 1, DockEdge.Left => 2, _ => 3
        };
        yield return Card("Ekran Kenarı Yerleşimi", "Üst Kenar (ada) veya Sol/Sağ (kenar bıçağı), Alt kenar ya da üst köşelerden birini seçin",
            Dropdown(new[] { ("Üst Kenar (Ada)", 0), ("Alt Kenar (Görev Çubuğunun Üstü)", 1), ("Sol Kenar (Yan Bıçak)", 2),
                ("Sağ Kenar (Yan Bıçak)", 3), ("Sol Üst Köşe", 4), ("Sağ Üst Köşe", 5) }, place, value => host.Update(o => value switch
            {
                1 => o with { Edge = DockEdge.Bottom },
                2 => o with { Edge = DockEdge.Left },
                3 => o with { Edge = DockEdge.Right },
                4 => o with { Edge = DockEdge.Top, TopOffset = -100 },
                5 => o with { Edge = DockEdge.Top, TopOffset = 100 },
                _ => o with { Edge = DockEdge.Top, TopOffset = o.TopOffset is <= -100 or >= 100 ? 0 : o.TopOffset }
            })), "kenar köşe yerleşim üst alt sol sağ");
        int idle = p.ThinLine ? 2 : p.Shape == TopShape.Notch ? 1 : 0;
        yield return Card("Boştaki Görünüm Stili", "İnce Çizgi (2–8 px şerit) yer kaplamaz; Kapsül hap şeklinde kalır; Çentik üst kenara yaslanır",
            Dropdown(new[] { ("Yüzen Kapsül Ada", 0), ("Ekran Çerçevesi Çentiği", 1), ("İnce Çizgi (Kenar)", 2) }, idle, value => host.Update(o => value switch
            {
                0 => o with { ThinLine = false, Shape = TopShape.Capsule },
                1 => o with { ThinLine = false, Shape = TopShape.Notch },
                _ => o with { ThinLine = true }
            })));
        if (p.Edge is DockEdge.Top or DockEdge.Bottom)
        {
            int offset = p.Edge == DockEdge.Bottom ? p.BottomOffset : p.TopOffset;
            yield return Card("Yatay Konum", "Ekran kenarı boyunca yatay konum. 0 ortalar; üst ve alt için ayrı saklanır.",
                SliderControl(-100, 100, offset, value => value == 0 ? "Ortada" : $"{(value < 0 ? "Sol" : "Sağ")} %{Math.Abs(value)}",
                    value => host.Update(o => o.Edge == DockEdge.Bottom ? o with { BottomOffset = value } : o with { TopOffset = value })));
        }
        else
        {
            yield return Card("Yan Dikey Merkez %", "Ekran kenarı boyunca dikey konum. %50 dikeyde ortalar.",
                SliderControl(0, 100, (p.SideOffset + 100) / 2, value => $"%{value}",
                    value => host.Update(o => o with { SideOffset = value * 2 - 100 })));
        }
        yield return Card("İnce Çizgi Kalınlığı", "İnce şeride daraldığındaki kalınlık (2 px = çok gizli, 8 px = dokunmaya uygun)",
            SliderControl(2, 8, p.LineThickness, value => $"{value} px", value => host.Update(o => o with { LineThickness = value })));
        if (!host.IsDemo)
            yield return Card("Ada Görünürlüğü Kısayolu", host.HotkeyUnavailable && p.VisibilityHotkey
                    ? "Bu kısayol başka bir uygulamada kayıtlı; kutuya tıklayıp farklı bir tuş birleşimine basın."
                    : "Adayı her yerden anında gösteren veya gizleyen genel kısayol. Değiştirmek için kutuya tıklayıp yeni birleşime basın.",
                HotkeyEditor(p), "alt h kısayol klavye");
        yield return Card("Tam Ekranda ve Oyunlarda Otomatik Gizle", "Dikkat dağıtmaması için tam ekran uygulamalar veya oyunlar çalışırken otomatik olarak gizlenir.",
            Toggle(p.HideFullscreen, value => host.Update(o => o with { HideFullscreen = value })), "oyun");
        yield return Card("Sihirli Sallama", "Adayı gösterip gizlemek için fareyi hızla yatay olarak ileri geri sallayın",
            Choices(new[] { ("Kapalı", ShakeSensitivity.Off), ("Düşük", ShakeSensitivity.Low), ("Orta", ShakeSensitivity.Normal), ("Yüksek", ShakeSensitivity.High) },
                p.Shake, value => host.Update(o => o with { Shake = value })), "fare sallama hassasiyet");
    }

    private int? internalBrightness;

    private IEnumerable<FrameworkElement> MonitorPage()
    {
        yield return Card("İmleci Takip Et", "Adayı fare imlecinin o an bulunduğu monitöre otomatik olarak taşır.",
            Toggle(host.Preferences.FollowCursor, value => host.Update(o => o with { FollowCursor = value })), "monitör imleç");
        foreach (var monitor in ExternalDisplays())
        {
            string name = monitor.Name;
            yield return Card(Loc.T("Parlaklık") + " · " + name, Loc.T("DDC/CI ile monitörün kendi parlaklığı. Kaydırıcıyı bırakınca uygulanır."),
                SliderControl(0, 100, monitor.Percent, value => $"%{value}", value => host.SetMonitorBrightness(monitor, value)),
                "parlaklık monitör ddc ekran");
        }
        internalBrightness ??= BrightnessWatcher.Read() ?? -1;
        if (internalBrightness >= 0)
            yield return Card(Loc.T("Parlaklık") + " · " + Loc.T("Dahili ekran"), Loc.T("Dizüstü ekranının parlaklığı (Windows ile aynı ayar)."),
                SliderControl(0, 100, internalBrightness.Value, value => $"%{value}", value => { if (BrightnessWatcher.Set(value)) internalBrightness = value; }),
                "parlaklık dizüstü dahili ekran laptop");
        string selected = host.CurrentMonitor;
        int index = 0;
        foreach (var screen in Screen.AllScreens.OrderByDescending(s => s.Primary))
        {
            index++;
            var monitor = screen;
            bool active = monitor.DeviceName == selected;
            var card = Card($"{Loc.T("Ekran")} {index}{(monitor.Primary ? " " + Loc.T("(Birincil)") : "")}",
                $"{Loc.T("Çözünürlük")}: {monitor.Bounds.Width} × {monitor.Bounds.Height}  •  {Loc.T("Sınırlar")}: [{monitor.Bounds.Left}, {monitor.Bounds.Top}]  •  {monitor.DeviceName}",
                active ? Badge("ETKİN", Mint, MintInk) : PillButton("Bu ekranı kullan", () => host.Update(o => o with { Monitor = monitor.DeviceName })),
                "monitör ekran " + monitor.DeviceName);
            if (active && card is Border border) border.BorderBrush = Mint;
            yield return card;
        }
    }

    private System.Threading.Tasks.Task<IReadOnlyList<ExternalMonitor>>? pendingDisplays;

    private IReadOnlyList<ExternalMonitor> ExternalDisplays()
    {
        if (host.IsDemo) return [];
        var request = MonitorBrightness.Catalog.GetAsync();
        if (request.IsCompletedSuccessfully) return request.Result;
        if (pendingDisplays != request) RefreshDisplaysAsync(request);
        return [];
    }

    private async void RefreshDisplaysAsync(System.Threading.Tasks.Task<IReadOnlyList<ExternalMonitor>> request)
    {
        pendingDisplays = request;
        var monitors = await request;
        if (pendingDisplays != request) return;
        pendingDisplays = null;
        if (IsLoaded && (current == "monitors" || search.Text.Length > 0)
            && (monitors.Count != 0 || !MonitorBrightness.Catalog.IsCurrent(request))) Refresh();
    }

    private IEnumerable<FrameworkElement> InteractionPage()
    {
        var p = host.Preferences;
        yield return Card("Tıklama veya Üzerine Gelme", "Kenarda bekleyince genişlet ya da yalnızca tıklayınca genişlet.",
            Choices(new[] { ("Yalnızca Tıklayınca", false), ("Kenara Gelince", true) }, p.EdgeTrigger,
                value => host.Update(o => o with { EdgeTrigger = value })), "kenarda bekleyince aç hover");
        yield return Card("Üzerine Gelme ve Çıkış Gecikmesi", "Adanın açılmadan önce kenarda ve kapanmadan önce dışarıda bekleme süresi.",
            Choices(new[] { ("Hızlı · 120 ms", EdgeResponse.Fast), ("Dengeli · 200 ms", EdgeResponse.Balanced), ("Yavaş · 400 ms", EdgeResponse.Deliberate) },
                p.HoverResponse, value => host.Update(o => o with { HoverResponse = value })), "kenar bekleme süresi");
        yield return Card("Kademeli Çentik Hareketi", "Yaylı yumuşatmalı ve içeriği gecikmeli gösteren kademeli genişleme.",
            Toggle(p.StaggeredMotion, value => host.Update(o => o with { StaggeredMotion = value })), "animasyon");
        yield return Card("Boştayken Tamamen Gizle", "Çalan medya, sayaç veya bildirim yokken ada görünmez olur; imleci yaklaştırınca yumuşakça belirir.",
            Toggle(p.IdleHide, value => host.Update(o => o with { IdleHide = value })), "gizle");
        yield return Card("Boştayken İnce Çizgiye Daral", "Hiçbir şey çalmazken ada ince bir şeride daralır; medya başlayınca kapsüle döner.",
            Toggle(p.IdleThin, value => host.Update(o => o with { IdleThin = value })), "otomatik ince çizgi");
        yield return Card("Kenar Algılama Alanı", "Kenara gelince açma hareketini algılayan şeridin kalınlığı.",
            SliderControl(2, 16, p.EdgeZone, value => $"{value} px", value => host.Update(o => o with { EdgeZone = value })), "kenar");
        yield return Card("Otomatik Geri Çekil", "Tıklayarak açtığınız panel, imleç ayrılınca kısa bir gecikmeyle kapanır. Sabitle ile açık tutabilirsiniz.",
            Toggle(p.AutoRetract, value => host.Update(o => o with { AutoRetract = value })));
        yield return Card("Çift Tıklamayla Genişlet", "Kapalı kapsül yalnızca çift tıklamayla açılır; açık panel tek tıklamayla kapanır.",
            Toggle(p.DoubleClickToExpand, value => host.Update(o => o with { DoubleClickToExpand = value })));
        yield return Card("İnce Çizgi Moduna Çift Tıklamayla Geç", "Kapsülün boş alanına çift tıklayarak ince çizgiye, çizginin yanına çift tıklayarak önceki biçime dönün.",
            Toggle(p.DoubleClickThinLine, value => host.Update(o => o with { DoubleClickThinLine = value })));
        yield return Card("Parça Değişince Kısa Göster", "Yeni parça başladığında ada birkaç saniye açılır. Aynı kaynaktan art arda gelen değişiklikler 8 saniye susturulur (Sessiz akış).",
            Toggle(p.TrackPopup, value => host.Update(o => o with { TrackPopup = value })), "bildirim otomatik açılır");
        yield return Card("Windows Ses Değişikliğini Adada Göster", "Ses seviyesi veya sessize alma değiştiğinde ada kısa süre genişleyip yeni düzeyi gösterir.",
            Toggle(p.VolumeOsd, value => host.Update(o => o with { VolumeOsd = value })), "ses göstergesi osd");
        yield return Card("Parlaklık Değişikliğini Adada Göster", "Ekran parlaklığı değiştiğinde (dizüstü veya Windows'un parlaklığını okuyabildiği monitörlerde) ada yeni düzeyi gösterir.",
            Toggle(p.BrightnessOsd, value => host.Update(o => o with { BrightnessOsd = value })), "parlaklık osd");
        yield return Card("Windows Ses Göstergesini Kiyan ile Değiştir", "Klavyenin ses tuşlarını Kiyan yakalar ve sesi kendisi değiştirir; Windows'un ses penceresi açılmaz, yalnızca Kiyan'ın göstergesi görünür. Kapatınca veya Kiyan kapanınca Windows davranışı geri gelir.",
            Toggle(p.HideWindowsOsd, value => host.Update(o => o with { HideWindowsOsd = value })), "osd windows gizle");
        var headphones = new StackPanel { Orientation = Orientation.Horizontal };
        headphones.Children.Add(PillButton("Önizle", host.PreviewHeadphones));
        headphones.Children.Add(Toggle(p.DeviceNotice, value => host.Update(o => o with { DeviceNotice = value })));
        yield return Card("Kulaklık ve Ses Çıkışı Bildirimi", "Varsayılan ses çıkışı değiştiğinde (ör. Bluetooth kulaklık bağlandığında) cihaz adını ve Windows bildiriyorsa pil halkasını gösterir.",
            headphones, "bluetooth kulaklık pil");
        yield return Card("Zamanlayıcı Ses Bildirimi", "Geri sayım bitince Windows bildirim sesi çalar.",
            Toggle(p.TimerSound, value => host.Update(o => o with { TimerSound = value })));
        if (!host.IsDemo)
            yield return Card("Windows Başlangıcında Çalıştır", "Windows'a giriş yaptığınızda Kiyan otomatik olarak başlar (yalnız bu kullanıcı).",
                Toggle(Startup.IsEnabled(), host.SetStartup), "otomatik başlangıç");
        yield return Card("Klavye ile Kullan", "Tab ile gezin. Sekme çubuğu gizliyken de Ctrl+Tab ile ileri, Ctrl+Shift+Tab ile geri gidin. Esc ile odağı bırakın.",
            PillButton("Klavye modunu başlat", host.KeyboardMode));
    }

    private IEnumerable<FrameworkElement> AppearancePage()
    {
        var p = host.Preferences;
        yield return Card("Uygulama Teması", "Koyu, Açık veya Windows sistem temasını izle seçeneğini belirleyin.",
            Choices(new[] { ("Koyu", ColorMode.Dark), ("Açık", ColorMode.Light), ("Sistem Varsayılanı", ColorMode.Windows) },
                p.Colors, value => host.Update(o => o with { Colors = value })));
        yield return Card("Yüzey", "Ada için OLED siyah, grafit, buzlu cam veya yumuşak renkli cam seçin. Siyah / Düz en düşük enerjiyi kullanır.",
            Choices(new[] { ("Siyah / Düz", SurfaceStyle.Black), ("Grafit", SurfaceStyle.Graphite), ("Cam", SurfaceStyle.Glass),
                ("Rosé", SurfaceStyle.Rose), ("Lavanta", SurfaceStyle.Lavender), ("Şeftali", SurfaceStyle.Peach), ("Sakura", SurfaceStyle.Sakura) },
                p.Surface, value => host.Update(o => o with { Surface = value })), "renk arka plan");
        yield return Card("Vurgu Parıltı Rengi", "Oynatma düğmesi, sekme vurguları ve saat için kullanılan renk. Albüm kapağı seçilirse renk çalan parçanın kapağından alınır; kapak yoksa Nane kullanılır.",
            Choices(new[] { ("Nane", AccentChoice.Mint), ("Mavi", AccentChoice.Blue), ("Mor", AccentChoice.Violet),
                ("Kehribar", AccentChoice.Amber), ("Gül", AccentChoice.Rose), ("Windows vurgusu", AccentChoice.Windows),
                ("Albüm kapağı", AccentChoice.Artwork) },
                p.Accent, value => host.Update(o => o with { Accent = value })), "vurgu rengi kapak albüm");
        yield return Card("Albüm Kapağı Ortam Arka Planı", "Çalan şarkının kapak renklerini panel boyunca bulanık bir ortam parıltısı olarak yayar.",
            Toggle(p.ArtworkAmbience, value => host.Update(o => o with { ArtworkAmbience = value })));
        yield return Card("Önizleme", "Paneli açıp değişiklikleri canlı görün.", PillButton("Paneli aç", host.Preview));
    }

    private IEnumerable<FrameworkElement> TabsPage()
    {
        var p = host.Preferences;
        yield return Card("Sekme Gezinme Stili", "Üstte simge değiştirici, gösterge noktaları veya metin etiketleri arasında seçim yapın.",
            Choices(new[] { ("Üst Simgeler", TabAppearance.Icons), ("Noktalar", TabAppearance.Dots), ("Metin", TabAppearance.Labels), ("Kapalı", TabAppearance.Hidden) },
                p.Tabs, value => host.Update(o => o with { Tabs = value })));
        yield return Card("İlerleme Çubuğu Stili", "Medya zaman çizgisi için görsel stili seçin: sade düz kaydırıcı veya oynarken hareket eden dalga.",
            Choices(new[] { ("Klasik Çizgi", SeekStyle.Classic), ("Dalgalı", SeekStyle.Wave), ("Ses Dalgası EQ", SeekStyle.Equalizer) },
                p.Seek, value => host.Update(o => o with { Seek = value })), "zaman çizgisi seek");
        yield return Card("Geniş Medya Adası", "Üst ve alt kenarda medya panelini tek satırlık geniş adada gösterir: kapak, başlık, ekolayzer, kaynak, hızlı uygulamalar ve denetimler yan yana, zaman çizgisi altta. Kapalıyken kompakt kart kullanılır.",
            Toggle(p.WideIsland, value => host.Update(o => o with { WideIsland = value })), "geniş yatay düzen ada medya");
        yield return Card("Kapalı Kapsülde Kalan Süre", "Müzik çalarken küçük kapsülde parçanın bitmesine kalan süreyi gösterir (ör. -2:37).",
            Toggle(p.CompactTrackTime, value => host.Update(o => o with { CompactTrackTime = value })), "kalan süre bitiş zaman");
        yield return Card("Müzik Radarı", "Bilgisayarınızda çalan müziği tek tıkla tanıyın. Düğmeye bastığınızda sistem sesinden 7 saniyelik örnek audd.io hizmetine gönderilir; başka veri gönderilmez. Anahtarsız günlük sınırlı deneme kullanılır; kendi AudD anahtarınızı eklerseniz sınır kalkar ve anahtar Windows hesabınıza bağlı şifrelenir.",
            Toggle(p.MusicRadarOn, value => host.Update(o => o with { MusicRadarOn = value })), "müzik tanıma radar shazam audd");
        if (p.MusicRadarOn && !host.IsDemo)
        {
            var radarRow = new StackPanel { Orientation = Orientation.Horizontal };
            if (SettingsHost.RadarHasToken)
            {
                radarRow.Children.Add(Badge("Anahtar kayıtlı", Mint, MintInk));
                radarRow.Children.Add(PillButton("Şimdi dinle", host.RadarNow));
                radarRow.Children.Add(PillButton("Anahtarı sil", host.ClearRadarToken, danger: true));
            }
            else
            {
                var key = new PasswordBox { Width = 190, Padding = new Thickness(8, 6, 8, 6), Background = Hover, Foreground = Ink, CaretBrush = Ink,
                    BorderBrush = CardLine, BorderThickness = new Thickness(1) };
                AutomationProperties.SetName(key, Loc.T("AudD API anahtarı"));
                radarRow.Children.Add(key);
                radarRow.Children.Add(PillButton("Kaydet", () => host.SaveRadarToken(key.Password)));
            }
            var hits = RadarHistory.Load();
            if (hits.Count > 0)
            {
                var list = new StackPanel { MinWidth = 260 };
                foreach (var hit in hits.Take(5))
                {
                    var line = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 2), HorizontalAlignment = HorizontalAlignment.Right };
                    line.Children.Add(new TextBlock { Text = hit.Label, Foreground = Ink, FontSize = 12, MaxWidth = 210, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
                    string label = hit.Label;
                    line.Children.Add(PillButton("Kopyala", () => { try { Clipboard.SetText(label); } catch (System.Runtime.InteropServices.COMException) { } }));
                    list.Children.Add(line);
                }
                list.Children.Add(PillButton("Geçmişi temizle", () => { RadarHistory.Clear(); Refresh(); }, danger: true));
                yield return Card("Son Tanınan Şarkılar", Loc.T("Müzik Radarı'nın tanıdığı son şarkılar; yalnız bu bilgisayarda tutulur.") + $" ({hits.Count})", list, "radar geçmiş şarkı");
            }
            yield return Card("AudD API Anahtarı (isteğe bağlı)", "Anahtarsız deneme günde birkaç tanımayla sınırlıdır. Daha fazlası için audd.io'dan anahtar alıp buraya yapıştırın.", radarRow, "api anahtar token");
        }
        yield return Card("Canlı Senkron Şarkı Sözleri", "Çalan parçanın sözlerini zamanına göre gösterir. Açıkken sanatçı adı, parça adı ve süre herkese açık LRCLIB hizmetine (lrclib.net) gönderilir; başka veri gönderilmez.",
            Toggle(p.Lyrics, value => host.Update(o => o with { Lyrics = value })), "söz lyrics");
        if (p.Lyrics)
            yield return Card("Küçük Adada Göster", "Kapalı kapsülde parça adı yerine o anki söz satırını gösterir.",
                Toggle(p.LyricsCompact, value => host.Update(o => o with { LyricsCompact = value })), "söz lyrics");
        if (p.Lyrics)
            yield return Card("Genişletilmiş Adada Göster", "Açık panelde o anki satırı sanatçı satırında vurgulu, sıradaki satırı soluk gösterir.",
                Toggle(p.LyricsExpanded, value => host.Update(o => o with { LyricsExpanded = value })), "söz lyrics genişletilmiş");
        yield return Card("Medya Sekmesi", "Kapak, parça bilgisi, kaynak rozeti, ekolayzer, zaman çizgisi ve oynatma denetimleri. Kapağa tıklamak oynatıcıyı öne getirir; rozete tıklamak oturumlar arasında geçer.", Badge("Her zaman"));
        yield return Card("Zamanlayıcı ve Kronometre Sekmesi", "Hızlı geri sayım zamanlayıcıları ve 50 tura kadar milisaniye hassasiyetinde kronometre.",
            Toggle(p.TimerTabOn, value => host.Update(o => o with { TimerTabOn = value })));
        yield return Card("Pano Yöneticisi Raf Sekmesi", "Arama, sabitleme, kategori filtreleri, görsel önizlemeler ve sürükle-bırak içeren pano rafı.",
            Toggle(p.ClipboardTabOn, value => host.Update(o => o with { ClipboardTabOn = value })));
        yield return Card("Hızlı Başlat ve Mini Uygulamalar Sekmesi", "Sık kullandığınız uygulamalar ve klasörler için üç hızlı erişim yuvası.",
            Toggle(p.LaunchTabOn, value => host.Update(o => o with { LaunchTabOn = value })));
    }

    private IEnumerable<FrameworkElement> LivePage()
    {
        var p = host.Preferences;
        yield return Card("Ağ ve Gecikme", "Modeme (varsayılan ağ geçidi) hafif ping ile Wi-Fi gecikmesini, seyrek olarak 1.1.1.1 ile internet erişimini izler. Kesinti veya 150 ms üstü gecikmede kapsülde uyarı gösterir. Başka veri gönderilmez.",
            Toggle(p.NetworkWatch, value => host.Update(o => o with { NetworkWatch = value })), "ağ internet ping gecikme wifi");
        yield return Card("NVIDIA Kayıt ve Anlık Tekrar", string.Format(Loc.T("Anlık tekrarın açılıp kapanmasını, {0} ile kaydedilenleri ve {1} kaydını bildirir; kayıt sürerken süreyi gösterir. Klasör"),
                NvidiaLogWatch.Hotkey("DVRHKey") ?? "Alt+F10", NvidiaLogWatch.Hotkey("ManualHKey") ?? "Alt+F9") + ": "
            + (NvidiaCaptureWatch.CaptureFolder() ?? Loc.T("bulunamadı")),
            Toggle(p.NvidiaWatch, value => host.Update(o => o with { NvidiaWatch = value })), "nvidia shadowplay alt f10 kayıt klip");
        yield return Card("Steam İndirmeleri", Loc.T("Steam oyun indirme ve güncellemelerinin ilerlemesini gösterir, bitince bildirir. Kütüphaneler") + ": "
            + (SteamWatch.Libraries() is { Count: > 0 } libraries ? string.Join(", ", libraries.Select(System.IO.Path.GetDirectoryName)) : Loc.T("bulunamadı")),
            Toggle(p.SteamWatch, value => host.Update(o => o with { SteamWatch = value })), "steam indirme güncelleme oyun");
        yield return Card("Tarayıcı İndirmeleri", "İndirilenler klasöründeki Edge / Chrome / Firefox indirmelerinin boyutunu ve hızını gösterir; bitince bildirir.",
            Toggle(p.BrowserDownloads, value => host.Update(o => o with { BrowserDownloads = value })), "indirme tarayıcı edge chrome");
        yield return Card("USB Cihazları ve Sürücüler", "Fare, klavye, oyun kumandası, kulaklık veya USB bellek takılınca / çıkarılınca cihazın adıyla kısa bildirim gösterir; bellekte tıklayınca sürücüyü açar. Tepsi menüsünde “Güvenli çıkar” bulunur.",
            Toggle(p.UsbNotice, value => host.Update(o => o with { UsbNotice = value })), "usb sürücü bellek çıkar fare gamepad kumanda");
        yield return Card("Rahatsız Etmeyin", "Windows'ta Rahatsız Etmeyin veya sunum modu açıkken kapsülde küçük bir ay simgesi gösterir.",
            Toggle(p.FocusNotice, value => host.Update(o => o with { FocusNotice = value })), "odak rahatsız etmeyin dnd sessiz");
        yield return Card("Mikrofon ve Kamera Göstergesi", "Bir uygulama mikrofonu veya kamerayı kullanırken kapsülde turuncu / yeşil nokta ve kısa bildirim gösterir. Mikrofon Windows ses sisteminden (o an mikrofondan ses alan uygulama), kamera Windows gizlilik kaydından ve Kiyan'ın kamera aynasından okunur; hiçbir şey kaydedilmez.",
            Toggle(p.PrivacyDots, value => host.Update(o => o with { PrivacyDots = value })), "mikrofon kamera gizlilik nokta discord");
        yield return Card("Klavye ve Caps Lock Bildirimi", "Klavye düzeni (ör. Türkçe Q ↔ English) veya Caps Lock değişince kapsülde kısa bildirim gösterir.",
            Toggle(p.KeyboardNotice, value => host.Update(o => o with { KeyboardNotice = value })), "klavye dil caps lock");
        yield return Card("Şarj ve Pil Bildirimi", "Şarj takılınca / çıkarılınca ve pil %20'nin altına düşünce kısa bildirim gösterir.",
            Toggle(p.BatteryNotice, value => host.Update(o => o with { BatteryNotice = value })), "şarj pil batarya");
        var hosts = Ssh.Hosts();
        yield return Card("Raspberry Pi Servis Sağlığı", Loc.T("Dakikada bir SSH ile (kendi anahtarınla, salt okunur) Docker konteynerlerini ve systemd birimlerini kontrol eder; duran veya sağlıksız servis olursa uyarır. Sunucu") + ": "
            + (host.PiHost ?? Loc.T("~/.ssh/config içinde bulunamadı")),
            Toggle(p.PiWatch, value => host.Update(o => o with { PiWatch = value })), "pi raspberry docker servis sağlık ssh");
        if (hosts.Count > 0)
            yield return Card("Pi Sunucusu", "SSH yapılandırmandaki takma ad.",
                Dropdown(hosts.Prepend("").Select(h => (h.Length == 0 ? "Otomatik" : h, h)).ToArray(), p.PiHost, value => host.Update(o => o with { PiHost = value })), "pi ssh sunucu");
        yield return Card("sleepytoken Gece Raporu", Loc.T("Yarım saatte bir Mac mini'deki en yeni sleepytoken raporuna bakar; yeni rapor varsa kapsülde gösterir, tıklayınca açar. Sunucu") + ": "
            + (host.SleepyHost ?? Loc.T("~/.ssh/config içinde bulunamadı")),
            Toggle(p.SleepyWatch, value => host.Update(o => o with { SleepyWatch = value })), "sleepytoken mac gece rapor");
    }

    private IEnumerable<FrameworkElement> ClockPage()
    {
        var p = host.Preferences;
        yield return Card("Boştaki Kapsül Bileşeni", "Medya yokken küçük kapsülün içinde hangi bilginin gösterileceğini seçin.",
            Choices(new[] { ("Saat", IdleWidget.Clock), ("Pil", IdleWidget.Battery), ("İşlemci", IdleWidget.Cpu), ("Bellek", IdleWidget.Memory), ("Yok", IdleWidget.None) },
                p.IdleInfo, value => host.Update(o => o with { IdleInfo = value })), "bileşen widget pil cpu işlemci");
        yield return Card("Boştaki Saat Stili", "Medya yokken üst veya alt kapsülde gösterilecek saat.",
            Choices(new[] { ("Kapalı", IdleClockStyle.Off), ("Klasik Kapsül", IdleClockStyle.Classic), ("Kalın Rakamlar", IdleClockStyle.Bold), ("Nokta Matris", IdleClockStyle.Dots) },
                p.Clock, value => host.Update(o => o with { Clock = value })), "saat kapsül");
        yield return Card("Müzik Çalarken Bileşeni Göster", "Pil veya İşlemci bileşeni seçiliyse müzik çalarken de parça adının yanında gösterir.",
            Toggle(p.WidgetWhilePlaying, value => host.Update(o => o with { WidgetWhilePlaying = value })), "bileşen pil cpu müzik");
        yield return Card("Müzik Çalarken Saati Göster", "Kompakt hap görünümünde müzik bilgilerinin yanında saati de göster.",
            Toggle(p.ClockWhilePlaying, value => host.Update(o => o with { ClockWhilePlaying = value })));
        yield return Card("Saat Biçimi", "Kapsül, görev çubuğu ve masaüstü saati için.",
            Choices(new[] { ("24 Saat", true), ("12 Saat", false) }, p.Clock24, value => host.Update(o => o with { Clock24 = value })));
        yield return Card("Masaüstü Tarih ve Saat Aracı", "Duvar kağıdının üzerinde duran kayan saat. Sürükleyerek taşıyın, fare tekerleğiyle ölçekleyin, sağ tıkla seçenekleri açın.",
            Toggle(p.DesktopClock, value => host.Update(o => o with { DesktopClock = value })), "widget masaüstü");
        if (p.DesktopClock)
        {
            yield return Card("Saat Estetik Stili", "Masaüstü saatinin görünümü.",
                Choices(new[] { ("Sade & Minimal", DeskClockStyle.Minimal), ("Retro Flip", DeskClockStyle.Flip),
                    ("Nokta Matris", DeskClockStyle.Dots), ("Editoryal Gün", DeskClockStyle.Editorial) },
                    p.DeskStyle, value => host.Update(o => o with { DeskStyle = value })), "widget");
            yield return Card("Rakam Rengi", "Masaüstü saatinin yazı rengi.",
                Choices(new[] { ("Saf Beyaz", DeskColor.White), ("Nane", DeskColor.Mint), ("Mavi", DeskColor.Blue), ("Kehribar", DeskColor.Amber) },
                    p.DeskInk, value => host.Update(o => o with { DeskInk = value })), "widget renk");
            yield return Card("Arka Plan", "Şeffaf (yalnız gölge) veya buzlu koyu cam.",
                Choices(new[] { ("Şeffaf", false), ("Cam", true) }, p.DeskGlass, value => host.Update(o => o with { DeskGlass = value })), "widget");
            yield return Card("Widget Ölçeği", "Fare tekerleğiyle de değiştirilebilir.",
                SliderControl(50, 250, p.DeskScale, value => $"%{value}", value => host.Update(o => o with { DeskScale = value })), "widget boyut");
            yield return Card("Saniyeyi Göster", "Saatin yanında saniyeleri gösterir.",
                Toggle(p.DeskSeconds, value => host.Update(o => o with { DeskSeconds = value })), "widget");
            yield return Card("Tarihi Göster", "Saatin üstünde veya altında tarihi gösterir.",
                Toggle(p.DeskDate, value => host.Update(o => o with { DeskDate = value })), "widget");
            yield return Card("Konumu Kilitle", "Kilitliyken saat sürüklenmez.",
                Toggle(p.DeskLocked, value => host.Update(o => o with { DeskLocked = value })), "widget");
        }
    }

    private IEnumerable<FrameworkElement> TaskbarPage()
    {
        var p = host.Preferences;
        yield return Card("Kiyan Görev Çubuğu", "Açık pencereleri simgeleriyle gösteren, canlı önizlemeli, medya denetimli ve saatli özel çubuk. Windows görev çubuğu yerinde kalır; isterseniz Windows'ta otomatik gizlemeyi açabilirsiniz.",
            Toggle(p.Taskbar, value => host.Update(o => o with { Taskbar = value })), "taskbar dock");
        if (!p.Taskbar) yield break;
        yield return Card("Biçim", "Çentik ekran kenarına yaslanır; Ada yuvarlatılmış bir kapsül olarak yüzer.",
            Choices(new[] { ("Ada", true), ("Çentik", false) }, p.TaskbarFloating, value => host.Update(o => o with { TaskbarFloating = value })));
        yield return Card("Konum", "Görev çubuğunu ekranın alt, sol veya sağ kenarına yerleştirin.",
            Choices(new[] { ("Alt", DockEdge.Bottom), ("Sol", DockEdge.Left), ("Sağ", DockEdge.Right) }, p.TaskbarEdge,
                value => host.Update(o => o with { TaskbarEdge = value })));
        yield return Card("Görev Çubuğu Boyutu", "Dizüstü veya ultra geniş ekranlar için simgeleri ve çubuk kalınlığını orantılı ölçekleyin.",
            Choices(new[] { ("%85 Sıkı", 85), ("%100 Varsayılan", 100), ("%115 Büyük", 115), ("%130 Çok Büyük", 130) }, p.TaskbarScale,
                value => host.Update(o => o with { TaskbarScale = value })));
        yield return Card("Masaüstü Çalışma Alanını Ayır", "Açıkken ekranı kaplayan pencereler çubuğun üstünde durur. Kapalıyken pencereler tam ekran kalır.",
            Toggle(p.TaskbarReserve, value => host.Update(o => o with { TaskbarReserve = value })), "appbar");
        yield return Card("Her Ekranda Göster", "Özel görev çubuğunu bağlı tüm monitörlerde gösterin; her çubuk kendi ekranındaki pencereleri listeler.",
            Toggle(p.TaskbarAllScreens, value => host.Update(o => o with { TaskbarAllScreens = value })), "monitör");
        yield return Card("Tam Ekran Pencerelerde Gizle", "Tam ekran uygulama ve oyunlara tüm ekranı verir.",
            Toggle(p.TaskbarHideFullscreen, value => host.Update(o => o with { TaskbarHideFullscreen = value })));
        yield return Card("Canlı Pencere Önizlemeleri", "Uygulama simgesinin üzerinde bekleyince pencerenin canlı DWM küçük resmini gösterir.",
            Toggle(p.TaskbarPreviews, value => host.Update(o => o with { TaskbarPreviews = value })), "thumbnail");
        yield return Card("Üzerine Gelince Simge Büyütme", "Simgeleri imleç altında yumuşakça büyütür.",
            Toggle(p.TaskbarMagnify, value => host.Update(o => o with { TaskbarMagnify = value })));
        yield return Card("Görev Çubuğunda Medya Kontrolleri", "Medya oynatılırken küçük albüm kapağı ve oynat/duraklat gösterir.",
            Toggle(p.TaskbarMedia, value => host.Update(o => o with { TaskbarMedia = value })));
    }

    private IEnumerable<FrameworkElement> ClipboardPage()
    {
        var p = host.Preferences;
        if (host.CanCaptureClipboard)
            yield return Card("Panoyu Otomatik Kaydet", "Kiyan açık olduğu sürece yeni kopyaları rafa ekler. Windows pano geçmişinden hariç tutulan içerik atlanır.",
                Toggle(p.CaptureClipboard, value => host.Update(o => o with { CaptureClipboard = value })), "pano geçmişi");
        yield return Card("Ekran Görüntüsü Bildirimi", "Ekran görüntüsü alınınca (Win+Shift+S, Ekran görüntüleri klasörüne kaydedilenler) kapsülde kısa bildirim gösterir; tıklayınca görsel rafa alınır. Görsel kartındaki “Metni kopyala” Windows'un çevrimdışı OCR'ını kullanır.",
            Toggle(p.ScreenshotNotice, value => host.Update(o => o with { ScreenshotNotice = value })), "ekran görüntüsü ocr metin");
        yield return Card("En Fazla Kayıt Sayısı", "En eski kayıtlar silinmeden önce saklanabilecek en fazla geçmiş kaydı. Kayıtlar Windows hesabınıza bağlı olarak şifrelenir.",
            Choices(ClipboardShelf.Limits.Select(limit => ($"{limit}", limit)).ToArray(), p.ClipLimit,
                value => host.Update(o => o with { ClipLimit = value })), "sınır limit");
        yield return Card("Otomatik Temizleme", "Seçilen süre dolunca sabitlenmemiş eski kayıtları otomatik olarak siler.",
            Choices(ClipboardShelf.Retentions.Select(days => (days == 0 ? "Kapalı" : $"{days} gün", days)).ToArray(), p.ClipRetention,
                value => host.Update(o => o with { ClipRetention = value })), "saklama süre");
        yield return Card("Gizlilik İstisnaları", "Pano kaydından hariç tutulacak uygulama adları, virgülle ayrılmış (ör. KeePass, 1Password, Bitwarden).",
            TextField(p.ClipExclusions, "AppName1, AppName2", value => host.Update(o => o with { ClipExclusions = value })), "parola gizlilik");
        yield return Card("Tüm Pano Geçmişini Temizle", "Raftaki tüm kayıtları kalıcı olarak siler.",
            PillButton("Geçmişi Temizle", host.ClearClipboard, danger: true));
    }

    private IEnumerable<FrameworkElement> LaunchPage()
    {
        yield return Card("Yuva Sayısı", "Genişletilmiş adadaki hızlı başlatma yuvası sayısı (1–10).",
            Choices(Enumerable.Range(1, Shortcuts.Count).Select(n => ($"{n}", n)).ToArray(), host.Preferences.LaunchSlots,
                value => host.Update(o => o with { LaunchSlots = value })), "kısayol yuvası ekle");
        yield return Card("Dosya Tepsisi", "Açıkken adaya bırakılan dosyalar kopyalanmaz, pano rafında “Dosya” olarak tutulur; oradan başka bir uygulamaya sürükleyebilir ya da panoya kopyalayabilirsiniz. Kapalıyken aşağıdaki klasöre kopyalanır.",
            Toggle(host.Preferences.DropToTray, value => host.Update(o => o with { DropToTray = value })), "dosya tepsi sürükle bırak");
        var drop = new StackPanel { Orientation = Orientation.Horizontal };
        drop.Children.Add(PillButton("Klasör seç…", host.PickDropFolder));
        if (host.Preferences.DropFolder is not null) drop.Children.Add(PillButton("Belgeler'e dön", () => host.Update(o => o with { DropFolder = null })));
        yield return Card("Bırakma Alanı Hedef Klasörü", Loc.T("Adaya sürükleyip bıraktığınız dosyalar buraya kopyalanır") + ": " + host.DropFolder, drop, "dosya sürükle bırak");
        if (Shortcuts.Popular() is { Count: > 0 } popular)
            yield return Card("Popüler Uygulamalarla Doldur", Loc.T("Boş yuvalara bu bilgisayarda kurulu popüler uygulamaları ve Windows araçlarını yerleştirir") + ": "
                + string.Join(", ", popular.Select(p => Loc.T(p.Name))),
                PillButton("Doldur", () => host.FillPopularShortcuts()), "hazır popüler uygulama doldur kısayol");
        for (int i = 0; i < Math.Clamp(host.Preferences.LaunchSlots, 1, Shortcuts.Count); i++)
        {
            int index = i;
            string? path = host.ShortcutPath(index);
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(QuickPick(index));
            row.Children.Add(PillButton("Uygulama…", () => host.AssignShortcut(index, ShortcutKind.Application)));
            row.Children.Add(PillButton("Klasör…", () => host.AssignShortcut(index, ShortcutKind.Folder)));
            if (path is not null) row.Children.Add(PillButton("Kaldır", () => host.RemoveShortcut(index), danger: true));
            yield return Card($"Yuva {index + 1}", path ?? "Boş · program, kısayol (.lnk) veya klasör seçin", row, "kısayol uygulama klasör");
        }
    }

    /// <summary>Yuva için hızlı seçim menüsü (kurulu popüler uygulamalar).</summary>
    private FrameworkElement QuickPick(int index)
    {
        Button? button = null;
        button = (Button)PillButton("Hızlı seçim ▾", () =>
        {
            var menu = new ContextMenu { PlacementTarget = button, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
            foreach (var (name, path) in Shortcuts.Popular())
            {
                var item = new MenuItem { Header = Loc.T(name) };
                if (AppIcons.For(path) is { } icon) item.Icon = new Image { Source = icon, Width = 16, Height = 16 };
                item.Click += (_, _) => host.SetShortcut(index, path);
                menu.Items.Add(item);
            }
            menu.IsOpen = true;
        });
        return button;
    }

    private IEnumerable<FrameworkElement> TextPage()
    {
        var p = host.Preferences;
        yield return Card("Metin ve Arayüz Ölçeği", "Ada, düğmeler ve yazılar orantılı olarak büyür veya küçülür.",
            Choices(new[] { ("%85 Sıkı", 85), ("%100 Varsayılan", 100), ("%115 Büyük", 115), ("%130 Çok Büyük", 130) }, p.TextScale,
                value => host.Update(o => o with { TextScale = value })), "yazı boyutu font");
        yield return Card("Canlı Ada Önizlemesi", "Ölçeğin etkisini görmek için paneli açın.", PillButton("Paneli aç", host.Preview));
        yield return Card("Ölçeği Sıfırla", "Standart %100 metin ve arayüz ölçeğine döner.",
            PillButton("Varsayılana Sıfırla (%100)", () => host.Update(o => o with { TextScale = 100 })));
    }

    private IEnumerable<FrameworkElement> LanguagePage()
    {
        var p = host.Preferences;
        yield return Card("Arayüz Dili", "Kiyan'ın menü, ayar ve ada metinleri. Değişiklik yeniden başlatınca tamamen uygulanır.",
            Choices(new[] { ("Türkçe", UiLanguage.Turkish), ("English", UiLanguage.English) }, p.Language,
                value => host.Update(o => o with { Language = value })), "language english türkçe");
        if (p.Language != Loc.Language)
            yield return Card("Yeniden Başlat", "Yeni dili uygulamak için Kiyan'ı yeniden başlatın.", PillButton("Şimdi yeniden başlat", host.Restart));
    }

    private IEnumerable<FrameworkElement> AboutPage()
    {
        yield return Card("Kiyan", (Loc.Language == UiLanguage.English ? $"Version {SettingsHost.Version} · A standalone media capsule for Windows 11. No admin rights needed; network only for lyrics, Music Radar and Pi/sleepytoken checks." : $"Sürüm {SettingsHost.Version} · Windows 11 için bağımsız medya kapsülü. Yönetici izni gerektirmez; ağı yalnız şarkı sözü, Müzik Radarı ve Pi / sleepytoken denetimi kullanır."),
            Badge("Yerel"));
        yield return Card("Evrensel Medya ve İlerleme", "Gerçek zamanlı ilerleme çubuğu, Windows medya oturumları arasında geçiş ve medya denetimleri.", Badge("SMTC"));
        yield return Card("Ana Ses Paneli", "Ses kaydırıcısı, sessize alma ve hoparlör düğmesinin üzerinde fare tekerleğiyle ayar.", Badge("Core Audio"));
        yield return Card("Dört Yerleşim", "Üst ada/çentik, alt kapsül ve sol/sağ kenar bıçağı; her biri için ince çizgi modu.", Badge("Yerleşim"));
        yield return Card("Kısayol Hareketleri", "Kenara gel · tıkla sabitle · kapağa tıkla oynatıcıyı aç · rozete tıkla oturum değiştir · tekerlekle ses · sağ tıkla durdur.", Badge("İpucu"));
        yield return InstallCard();
        var backup = new StackPanel { Orientation = Orientation.Horizontal };
        backup.Children.Add(PillButton("Yedekle…", host.BackupSettings));
        backup.Children.Add(PillButton("Geri yükle…", host.RestoreSettings));
        yield return Card("Ayar Yedeği", "Tüm Kiyan ayarlarını tek bir JSON dosyasına kaydeder ya da yedekten geri yükler. Pano kayıtları ve AudD anahtarı dahil değildir.",
            backup, "yedek dışa aktar içe aktar json");
        yield return Card("Kaynak Kullanımı ve Günlük", SettingsHost.ResourceUsage() + " · " + Loc.T("Günlük yalnız bu bilgisayarda tutulur (son 5 gün)."),
            PillButton("Günlük klasörü", SettingsHost.OpenLogs), "log günlük hata ram cpu bellek");
        yield return Card("Karşılama Ekranını Tekrarla", "İlk açılıştaki “merhaba” ekranını yeniden gösterir.",
            PillButton("Göster", () => host.Update(o => o with { WelcomeShown = false })));
        yield return Card("Kiyan'ı Kapat", "Kapsülü ve bu pencereyi kapatır.", PillButton("Kapat", host.Quit, danger: true));
    }

    private FrameworkElement InstallCard()
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        if (Installer.RunningInstalled)
        {
            row.Children.Add(Badge("Kurulu", Mint, MintInk));
            row.Children.Add(PillButton("Kısayolları onar", host.InstallApp));
            row.Children.Add(PillButton("Kaldır", host.UninstallApp, danger: true));
            return Card("Masaüstü Uygulaması", Loc.T("Kiyan bu kullanıcı için kurulu: Başlat menüsü, masaüstü kısayolu ve Ayarlar › Uygulamalar listesinde görünür.") + " " + Installer.InstallFolder,
                row, "kur kurulum kaldır başlat menüsü masaüstü kısayol");
        }
        row.Children.Add(PillButton("Kur", host.InstallApp));
        return Card("Masaüstü Uygulaması Olarak Kur", "Kiyan'ı yönetici izni olmadan bu kullanıcıya kurar: Başlat menüsü ve masaüstü kısayolu oluşturur, Ayarlar › Uygulamalar listesine ekler. Kurulu kopya açılır.",
            row, "kur kurulum başlat menüsü masaüstü kısayol");
    }

    // ---------- Yapı taşları ----------

    private FrameworkElement NavItem(Page page)
    {
        bool selected = page.Id == current && search.Text.Length == 0;
        var grid = new Grid { Height = 40 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(30) });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        var icon = Glyph(page.Icon, Freeze(new SolidColorBrush(page.Tint)), 15);
        grid.Children.Add(icon);
        var label = new TextBlock { Text = Loc.T(page.Title), VerticalAlignment = VerticalAlignment.Center, FontSize = 13, Foreground = Ink, TextTrimming = TextTrimming.CharacterEllipsis };
        Grid.SetColumn(label, 1);
        grid.Children.Add(label);
        var plate = new Border
        {
            Child = grid, CornerRadius = new CornerRadius(7), Padding = new Thickness(10, 0, 8, 0), Margin = new Thickness(10, 1, 10, 1),
            Background = selected ? Hover : Brushes.Transparent, Cursor = Cursors.Hand
        };
        var outer = new Grid();
        outer.Children.Add(plate);
        if (selected)
            outer.Children.Add(new Border { Width = 3, Height = 18, CornerRadius = new CornerRadius(1.5), Background = Mint, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(10, 0, 0, 0) });
        var button = new Button { Content = outer, Template = Bare(), Focusable = true, FocusVisualStyle = null };
        AutomationProperties.SetName(button, Loc.T(page.Title));
        button.MouseEnter += (_, _) => { if (!selected) plate.Background = Hover; };
        button.MouseLeave += (_, _) => { if (!selected) plate.Background = Brushes.Transparent; };
        button.Click += (_, _) => { current = page.Id; search.Clear(); Render(); scroller.ScrollToTop(); };
        return button;
    }

    private static FrameworkElement Heading(string title, string subtitle)
    {
        var panel = new StackPanel { Margin = new Thickness(0, 0, 0, 18) };
        panel.Children.Add(new TextBlock { Text = title, FontSize = 22, FontWeight = FontWeights.SemiBold });
        panel.Children.Add(new TextBlock { Text = subtitle, Foreground = Muted, FontSize = 12.5, Margin = new Thickness(0, 4, 0, 0), TextWrapping = TextWrapping.Wrap });
        return panel;
    }

    private static FrameworkElement Card(string title, string description, FrameworkElement control, string keywords = "")
    {
        string sourceTitle = title, sourceDescription = description;
        title = Loc.T(title);
        description = Loc.T(description);
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 170 });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 18, 0) };
        text.Children.Add(new TextBlock { Text = title, FontSize = 14, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
        text.Children.Add(new TextBlock { Text = description, FontSize = 12, Foreground = Muted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) });
        grid.Children.Add(text);
        control.VerticalAlignment = VerticalAlignment.Center;
        control.HorizontalAlignment = HorizontalAlignment.Right;
        // 330 px'de üç seçenekli gruplar (ör. Hızlı / Dengeli / Yavaş gecikme) iki satıra kırılıyordu.
        control.MaxWidth = 380;
        Grid.SetColumn(control, 1);
        grid.Children.Add(control);
        AutomationProperties.SetName(control, title);
        return new Border
        {
            Child = grid, Background = CardFill, BorderBrush = CardLine, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10), Padding = new Thickness(18, 15, 16, 15), Margin = new Thickness(0, 0, 0, 12),
            Tag = $"{title} {description} {keywords} {sourceTitle} {sourceDescription} {control.Tag as string}"
        };
    }

    private static string OptionLabels<T>((string Label, T Value)[] options) =>
        string.Join(" ", options.Select(option => $"{option.Label} {Loc.T(option.Label)}"));

    private FrameworkElement Choices<T>((string Label, T Value)[] options, T selected, Action<T> choose)
    {
        var wrap = new WrapPanel { Tag = OptionLabels(options), HorizontalAlignment = HorizontalAlignment.Right };
        foreach (var (label, value) in options)
        {
            bool on = EqualityComparer<T>.Default.Equals(value, selected);
            var chip = new Button
            {
                Content = new TextBlock { Text = Loc.T(label), FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = on ? Brushes.Black : Ink },
                Template = PillTemplate(on ? Brushes.White : ChipFill, on ? Brushes.White : CardLine),
                Margin = new Thickness(6, 3, 0, 3), Cursor = Cursors.Hand
            };
            AutomationProperties.SetName(chip, Loc.T(label));
            AutomationProperties.SetItemStatus(chip, on ? "Seçili" : "");
            chip.Click += (_, _) => choose(value);
            wrap.Children.Add(chip);
        }
        return wrap;
    }

    /// <summary>Dynamic Edge'deki gibi açılır liste: seçili değer ve ok; tıklayınca koyu seçenek menüsü.</summary>
    private FrameworkElement Dropdown<T>((string Label, T Value)[] options, T selected, Action<T> choose)
    {
        string current = options.FirstOrDefault(option => EqualityComparer<T>.Default.Equals(option.Value, selected)).Label ?? options[0].Label;
        var row = new Grid { Width = 214 };
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.Children.Add(new TextBlock { Text = Loc.T(current), Foreground = Ink, FontSize = 12.5, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
        var chevron = Glyph("M 0,0 L 5,5 L 10,0", Muted, 10);
        chevron.Height = 6;
        Grid.SetColumn(chevron, 1);
        row.Children.Add(chevron);
        var button = new Button
        {
            Tag = OptionLabels(options), Content = row, Cursor = Cursors.Hand, Template = BoxTemplate(Hover, CardLine), HorizontalAlignment = HorizontalAlignment.Right
        };
        AutomationProperties.SetName(button, Loc.T(current));
        button.Click += (_, _) =>
        {
            var list = new StackPanel();
            var popup = new Popup
            {
                PlacementTarget = button, Placement = PlacementMode.Bottom, StaysOpen = false, AllowsTransparency = true,
                VerticalOffset = 4, PopupAnimation = PopupAnimation.Fade,
                Child = new Border
                {
                    Child = list, Background = Side, BorderBrush = CardLine, BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(8), Padding = new Thickness(4), MinWidth = button.ActualWidth
                }
            };
            foreach (var (label, value) in options)
            {
                bool on = EqualityComparer<T>.Default.Equals(value, selected);
                var chosen = value;
                var text = new TextBlock { Text = Loc.T(label), Foreground = Ink, FontSize = 12.5, FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal };
                var item = new Button { Content = text, Cursor = Cursors.Hand, Template = BoxTemplate(on ? SelectedFill : Brushes.Transparent, Brushes.Transparent, hover: true),
                    HorizontalContentAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 1, 0, 1) };
                AutomationProperties.SetName(item, Loc.T(label));
                item.Click += (_, _) => { popup.IsOpen = false; choose(chosen); };
                list.Children.Add(item);
            }
            popup.IsOpen = true;
        };
        return button;
    }

    private static ControlTemplate BoxTemplate(Brush fill, Brush line, bool hover = false)
    {
        var template = new ControlTemplate(typeof(Button));
        var border = new FrameworkElementFactory(typeof(Border), "Plate");
        border.SetValue(Border.BackgroundProperty, fill);
        border.SetValue(Border.BorderBrushProperty, line);
        border.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
        border.SetValue(Border.PaddingProperty, new Thickness(12, 7, 12, 7));
        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Stretch);
        border.AppendChild(presenter);
        template.VisualTree = border;
        var over = new Trigger { Property = IsMouseOverProperty, Value = true };
        over.Setters.Add(hover ? new Setter(Border.BackgroundProperty, Hover, "Plate") : new Setter(Border.BorderBrushProperty, Muted, "Plate"));
        template.Triggers.Add(over);
        var focus = new Trigger { Property = IsKeyboardFocusedProperty, Value = true };
        focus.Setters.Add(new Setter(Border.BorderBrushProperty, Mint, "Plate"));
        template.Triggers.Add(focus);
        return template;
    }

    private static FrameworkElement Toggle(bool on, Action<bool> change)
    {
        var track = new Border { Width = 40, Height = 20, CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1.2) };
        var knob = new Ellipse { Width = on ? 12 : 11, Height = on ? 12 : 11, HorizontalAlignment = on ? HorizontalAlignment.Right : HorizontalAlignment.Left, Margin = new Thickness(4, 0, 4, 0) };
        track.Child = knob;
        track.Background = on ? Mint : Brushes.Transparent;
        track.BorderBrush = on ? Mint : Muted;
        knob.Fill = on ? MintInk : Muted;
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(track);
        row.Children.Add(new TextBlock { Text = Loc.T(on ? "Açık" : "Kapalı"), Width = 44, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Foreground = Ink });
        var button = new ToggleButton { Content = row, IsChecked = on, Template = Bare(), Cursor = Cursors.Hand };
        button.Checked += (_, _) => { if (!on) change(true); };
        button.Unchecked += (_, _) => { if (on) change(false); };
        return button;
    }

    private static FrameworkElement SliderControl(int min, int max, int value, Func<int, string> format, Action<int> commit)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        var slider = new Slider
        {
            Minimum = min, Maximum = max, Value = value, Width = 190, IsSnapToTickEnabled = true, TickFrequency = 1,
            SmallChange = 1, LargeChange = Math.Max(1, (max - min) / 10), IsMoveToPointEnabled = true, VerticalAlignment = VerticalAlignment.Center
        };
        slider.Template = SliderTemplate();
        var label = new TextBlock { Text = format(value), Width = 66, Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeights.SemiBold };
        bool dragging = false;
        slider.ValueChanged += (_, e) => { label.Text = format((int)Math.Round(e.NewValue)); if (!dragging && !slider.IsMouseCaptureWithin) commit((int)Math.Round(e.NewValue)); };
        slider.PreviewMouseLeftButtonDown += (_, _) => dragging = true;
        slider.PreviewMouseLeftButtonUp += (_, _) => { dragging = false; slider.Dispatcher.BeginInvoke(new Action(() => commit((int)Math.Round(slider.Value)))); };
        slider.LostMouseCapture += (_, _) => { if (dragging) { dragging = false; commit((int)Math.Round(slider.Value)); } };
        row.Children.Add(slider);
        row.Children.Add(label);
        return row;
    }

    private static FrameworkElement PillButton(string text, Action click, bool danger = false)
    {
        var button = new Button
        {
            Content = new TextBlock { Text = Loc.T(text), FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = danger ? Freeze(Rgb(0xFF, 0x86, 0x86)) : Ink },
            Template = PillTemplate(danger ? Freeze(Rgb(0x34, 0x16, 0x19)) : ChipFill, danger ? Freeze(Rgb(0x5A, 0x22, 0x27)) : CardLine),
            Margin = new Thickness(6, 2, 0, 2), Cursor = Cursors.Hand
        };
        AutomationProperties.SetName(button, Loc.T(text));
        button.Click += (_, _) => click();
        return button;
    }

    private FrameworkElement HotkeyEditor(OverlayPreferences p)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        var box = new TextBox
        {
            Text = OverlayHotkey.Describe(p.HotkeyModifiers, p.HotkeyKey), Width = 130, IsReadOnly = true, IsReadOnlyCaretVisible = false,
            Padding = new Thickness(8, 6, 8, 6), Background = Hover, Foreground = Ink, BorderBrush = CardLine, BorderThickness = new Thickness(1),
            FontSize = 12.5, FontWeight = FontWeights.SemiBold, TextAlignment = TextAlignment.Center, Cursor = Cursors.Hand,
            ToolTip = Loc.T("F10 veya tuş birleşimi (ör. Ctrl+Alt+K)")
        };
        box.Template = RoundedTextBox();
        AutomationProperties.SetName(box, "Görünürlük kısayolu");
        box.GotKeyboardFocus += (_, _) => box.Text = "Tuşlara basın…";
        box.LostKeyboardFocus += (_, _) => box.Text = OverlayHotkey.Describe(host.Preferences.HotkeyModifiers, host.Preferences.HotkeyKey);
        box.PreviewKeyDown += (_, e) =>
        {
            e.Handled = true;
            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin) return;
            if (key == Key.Escape) { Keyboard.ClearFocus(); return; }
            uint modifiers = 0;
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Alt)) modifiers |= 0x1;
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) modifiers |= 0x2;
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) modifiers |= 0x4;
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Windows)) modifiers |= 0x8;
            uint virtualKey = (uint)KeyInterop.VirtualKeyFromKey(key);
            if (!OverlayHotkey.Allows(modifiers, virtualKey)) { box.Text = Loc.T("F10 veya birleşim"); return; }
            host.Update(o => o with { HotkeyModifiers = modifiers, HotkeyKey = virtualKey, VisibilityHotkey = true });
        };
        row.Children.Add(box);
        row.Children.Add(new Border { Width = 10 });
        row.Children.Add(Toggle(p.VisibilityHotkey, value => host.Update(o => o with { VisibilityHotkey = value })));
        return row;
    }

    private static FrameworkElement TextField(string value, string placeholder, Action<string> commit)
    {
        var box = new TextBox
        {
            Text = value, Width = 240, Padding = new Thickness(8, 6, 8, 6), Background = Hover, Foreground = Ink, CaretBrush = Ink,
            BorderBrush = CardLine, BorderThickness = new Thickness(1), FontSize = 12.5, ToolTip = placeholder
        };
        box.Template = RoundedTextBox();
        box.LostKeyboardFocus += (_, _) => { if (box.Text != value) commit(box.Text.Trim()); };
        box.KeyDown += (_, e) => { if (e.Key == Key.Enter) commit(box.Text.Trim()); };
        return box;
    }

    private static FrameworkElement Badge(string text, Brush? fill = null, Brush? ink = null) => new Border
    {
        Background = fill ?? ChipFill, CornerRadius = new CornerRadius(6), Padding = new Thickness(9, 3, 9, 4),
        Child = new TextBlock { Text = Loc.T(text), FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = ink ?? Amber }
    };

    private static FrameworkElement Glyph(string data, Brush brush, double size) => new System.Windows.Shapes.Path
    {
        Data = Glyphs.Parse(data), Stroke = brush, StrokeThickness = 1.6, Width = size, Height = size, Stretch = Stretch.Uniform,
        StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
        VerticalAlignment = VerticalAlignment.Center
    };

    private static ControlTemplate Bare()
    {
        var template = new ControlTemplate(typeof(ButtonBase));
        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.BackgroundProperty, Brushes.Transparent);
        border.AppendChild(presenter);
        template.VisualTree = border;
        return template;
    }

    private static ControlTemplate PillTemplate(Brush fill, Brush line)
    {
        var template = new ControlTemplate(typeof(Button));
        var border = new FrameworkElementFactory(typeof(Border), "Plate");
        border.SetValue(Border.BackgroundProperty, fill);
        border.SetValue(Border.BorderBrushProperty, line);
        border.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(14));
        border.SetValue(Border.PaddingProperty, new Thickness(13, 5, 13, 6));
        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
        border.AppendChild(presenter);
        template.VisualTree = border;
        var hover = new Trigger { Property = IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(OpacityProperty, .82, "Plate"));
        template.Triggers.Add(hover);
        var focus = new Trigger { Property = IsKeyboardFocusedProperty, Value = true };
        focus.Setters.Add(new Setter(Border.BorderBrushProperty, Mint, "Plate"));
        template.Triggers.Add(focus);
        return template;
    }

    private static ControlTemplate RoundedTextBox()
    {
        var template = new ControlTemplate(typeof(TextBox));
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(BackgroundProperty));
        border.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(BorderBrushProperty));
        border.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(BorderThicknessProperty));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
        var host = new FrameworkElementFactory(typeof(ScrollViewer), "PART_ContentHost");
        // Padding'i TextBox kendisi metin alanına uygular; burada ayrıca kenar boşluğu verilirse iki kez eklenir ve yazı sağa kayar.
        // Metin alanı kutunun içinde dikeyde ortalı: imleç ve yer tutucu yazı aynı hizada başlar.
        host.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        border.AppendChild(host);
        template.VisualTree = border;
        return template;
    }

    private static ControlTemplate SliderTemplate() => (ControlTemplate)System.Windows.Markup.XamlReader.Parse("""
        <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" TargetType="Slider">
          <Grid Background="Transparent" Height="22">
            <Track x:Name="PART_Track" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" VerticalAlignment="Center">
              <Track.DecreaseRepeatButton>
                <RepeatButton Command="Slider.DecreaseLarge" Focusable="False">
                  <RepeatButton.Template><ControlTemplate TargetType="RepeatButton"><Border Background="Transparent" Height="18"><Border Height="3" CornerRadius="1.5" Background="#2F8CFF"/></Border></ControlTemplate></RepeatButton.Template>
                </RepeatButton>
              </Track.DecreaseRepeatButton>
              <Track.IncreaseRepeatButton>
                <RepeatButton Command="Slider.IncreaseLarge" Focusable="False">
                  <RepeatButton.Template><ControlTemplate TargetType="RepeatButton"><Border Background="Transparent" Height="18"><Border Height="3" CornerRadius="1.5" Background="#4A4B52"/></Border></ControlTemplate></RepeatButton.Template>
                </RepeatButton>
              </Track.IncreaseRepeatButton>
              <Track.Thumb>
                <Thumb><Thumb.Template><ControlTemplate TargetType="Thumb"><Border Width="8" Height="20" CornerRadius="4" Background="#2F8CFF"/></ControlTemplate></Thumb.Template></Thumb>
              </Track.Thumb>
            </Track>
          </Grid>
        </ControlTemplate>
        """);

    private static Style DarkScrollBar() => (Style)System.Windows.Markup.XamlReader.Parse("""
        <Style xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" TargetType="ScrollBar">
          <Setter Property="Width" Value="8"/>
          <Setter Property="MinWidth" Value="8"/>
          <Setter Property="Template">
            <Setter.Value>
              <ControlTemplate TargetType="ScrollBar">
                <Grid Background="Transparent">
                  <Track x:Name="PART_Track" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" IsDirectionReversed="True">
                    <Track.Thumb>
                      <Thumb><Thumb.Template><ControlTemplate TargetType="Thumb"><Border CornerRadius="3" Background="#3A3D45" Margin="1,2"/></ControlTemplate></Thumb.Template></Thumb>
                    </Track.Thumb>
                  </Track>
                </Grid>
              </ControlTemplate>
            </Setter.Value>
          </Setter>
        </Style>
        """);

    private static string Normalize(string value)
    {
        var builder = new StringBuilder();
        foreach (char raw in value.Trim().ToLower(CultureInfo.GetCultureInfo("tr-TR")))
            builder.Append(raw switch { 'ı' => 'i', 'ğ' => 'g', 'ü' => 'u', 'ş' => 's', 'ö' => 'o', 'ç' => 'c', 'â' => 'a', 'î' => 'i', 'û' => 'u', _ => raw });
        return builder.ToString();
    }

    private static SolidColorBrush Rgb(byte r, byte g, byte b) => new(Color.FromRgb(r, g, b));
    private static Brush Freeze(Brush brush) { brush.Freeze(); return brush; }

    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
}
