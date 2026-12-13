using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace Kiyan;

/// <summary>
/// Geniş medya adasının sade düzeni (Kiyan 2.3 panel taslağı):
/// 1) önceki / oynat / sonraki büyük, ses-sabitle-ayar küçük ve soluk; durdur, radar, kaynak ve hızlı başlat “⋯” menüsünde;
/// 2) 64 px kapak ve çevresinde kapak renginde parıltı, büyük başlık;
/// 3) ortada şarkı sözü (o anki + sonraki satır) ya da durum bilgisi;
/// 4) sekme satırında “Medya” yazısı yerine tıklanabilir canlı etkinlik etiketleri;
/// 5) kalın zaman çizgisi;
/// 6) müzik yokken saat, pil, son kopyalanan ve hızlı başlat.
/// Kart (yan kenar) düzeni değişmez.
/// </summary>
public partial class CapsuleWindow
{
    private const double WideCover = 64;
    private bool wideMediaApplied;
    private double mediaWidth = DockLayout.WideWidth;
    // Ek alanı başlık ve sözler arasında eşit paylaş.
    private const double TitleBase = 130;
    private const double TitleShare = .5;

    internal static double LyricsWidth(double title, double available) =>
        Math.Min(available, Math.Clamp(DockLayout.WideWidth + Math.Ceiling((title - TitleBase) / TitleShare), DockLayout.WideWidth, 920));

    private void FitLyrics()
    {
        bool reserve = wideMediaApplied && preferences.Lyrics && !preferences.LyricsExpanded && lyricLines.Count > 0;
        double width = DockLayout.WideWidth;
        if (reserve)
        {
            // Şarkı sözü değiştikçe panelin boyutu oynamasın.
            double available = Math.Floor(AvailableWorkArea(Display()).Width / Native.DpiScale(handle) / UiScale);
            width = LyricsWidth(Math.Max(TextWidth(TrackTitle) + 14, TextWidth(TrackDetail)), available);
        }
        if (wideMediaApplied)
        {
            double budget = Math.Max(70, TitleBase + (width - DockLayout.WideWidth) * TitleShare);
            TrackTitle.MaxWidth = reserve ? budget - 14 : 230;
            TrackDetail.MaxWidth = reserve ? budget : 230;
        }
        if (mediaWidth == width) return;
        mediaWidth = width;
        if (expanded && WideMedia) Animate(WidthProperty, width * UiScale, 200);
    }

    /// <summary>ApplyMediaArrangement'tan çağrılır: geniş ve kart düzeni arasında yalnız bu dosyanın değiştirdiklerini geçirir.</summary>
    private void ApplyWideMedia(bool wide)
    {
        if (wideMediaApplied == wide) return;
        wideMediaApplied = wide;
        MediaRow0.Height = new GridLength(wide ? 72 : 54);
        MediaPane.ColumnDefinitions[0].Width = new GridLength(wide ? WideCover + 10 : 52);
        // Başlık kendi genişliğinde, orta alan esnek: söz / bilgi başlık ile düğmeler arasına ortalanır.
        MediaPane.ColumnDefinitions[1].Width = wide ? GridLength.Auto : new GridLength(1, GridUnitType.Star);
        MediaPane.ColumnDefinitions[2].Width = wide ? new GridLength(1, GridUnitType.Star) : GridLength.Auto;
        OpenPlayer.Width = OpenPlayer.Height = wide ? WideCover : 44;
        TrackTitle.FontSize = wide ? 17 : 14;
        TrackDetail.FontSize = wide ? 12.5 : 12;
        TitleBlock.Margin = wide ? new Thickness(6, 0, 10, 0) : new Thickness(2, 0, 6, 0);
        ToolsPlate.Padding = wide ? new Thickness(5, 4, 5, 4) : new Thickness(0);
        if (wide) ToolsPlate.SetResourceReference(Border.BackgroundProperty, "ControlFill");
        else ToolsPlate.ClearValue(Border.BackgroundProperty);
        TrackTitle.MaxWidth = wide ? 230 : 214;
        TrackDetail.MaxWidth = wide ? 230 : double.PositiveInfinity;

        foreach (var button in new[] { Previous, Next })
        {
            button.Width = button.Height = wide ? 36 : double.NaN;
            button.Padding = new Thickness(wide ? 11 : 9);
        }
        Play.Width = Play.Height = wide ? 44 : 34;
        UpdatePlayPadding();
        PlaybackGroup.Margin = wide ? new Thickness(6, 0, 12, 0) : new Thickness(0);

        // İkincil düğmeler: küçük, saydam, soluk.
        foreach (var button in new[] { VolumeButton, PinPanel, Options, MoreButton })
        {
            if (wide)
            {
                button.Width = button.Height = 26;
                button.Padding = new Thickness(5);
                button.Background = Brushes.Transparent;
                button.SetResourceReference(ForegroundProperty, "MutedInk");
            }
            else
            {
                button.ClearValue(WidthProperty); button.ClearValue(HeightProperty);
                button.ClearValue(BackgroundProperty); button.ClearValue(ForegroundProperty);
                button.Padding = new Thickness(button == PinPanel ? 8 : 7);
            }
        }
        MoreButton.Visibility = wide ? Visibility.Visible : Visibility.Collapsed;
        // “⋯” menüsüne taşınanlar
        Stop.Visibility = Visibility.Collapsed;
        RadarButton.Visibility = !wide && preferences.MusicRadarOn ? Visibility.Visible : Visibility.Collapsed;
        Source.Visibility = wide ? Visibility.Collapsed : Visibility.Visible;
        QuickLaunch.Visibility = wide ? Visibility.Collapsed : Visibility.Visible;
        ApplySeekStyle();
        UpdateWideExtras();
        RenderActivityStrip();
    }

    /// <summary>Kapak parıltısı, orta alan ve müzik yokken pano; her medya okumasında ve saniyelik sayaçta tazelenir.</summary>
    internal void UpdateWideExtras()
    {
        bool wide = wideMediaApplied;
        FitLyrics();
        // 2) Kapak rengi parıltısı
        UpdateCoverGlow();

        // 6) Müzik yokken pano
        bool noMedia = trackSources == 0 && !IsDemoWithSession;
        bool radar = RadarMessage is not null;
        bool dash = wide && noMedia && !radar && MediaPane.Visibility == Visibility.Visible;
        IdleDash.Visibility = dash ? Visibility.Visible : Visibility.Collapsed;
        // Ayarlar, ses, sabitle ve ⋯ müzik yokken de elde olsun: düğme satırı panonun üstüne çıkar, oynatma düğmeleri gizlenir.
        System.Windows.Controls.Panel.SetZIndex(ControlRow, dash ? 1 : 0);
        Grid.SetRowSpan(ControlRow, dash ? 4 : 1);
        PlaybackGroup.Visibility = dash ? Visibility.Collapsed : Visibility.Visible;
        System.Windows.Controls.Panel.SetZIndex(AudioPane, dash ? 1 : 0);
        if (dash) UpdateDash();

        // 3) Orta alan: söz varsa sonraki satır, yoksa durum bilgisi
        bool lyric = preferences.Lyrics && !radar && LyricText.Text.Length > 0;
        LyricViewport.Visibility = lyric ? Visibility.Visible : Visibility.Collapsed;
        // Genişletilmiş söz modunda orta satır zaten sıradaki satırı gösterir; ikinci kez gösterilmez.
        bool pair = wide && lyric && !preferences.LyricsExpanded;
        if (!pair) StopLyricRoll();
        LyricNext.Visibility = !pair ? Visibility.Collapsed :
            LyricNext.Text.Length > 0 ? Visibility.Visible : Visibility.Hidden;
        bool info = wide && !radar && !lyric && !noMedia;
        if (info) MiddleInfo.Text = MiddleInfoText();
        // Uzun başlıkta orta alan daralır: yarım kesik bilgi ("%1…") göstermek yerine hiç gösterme.
        if (info && MiddleStack.ActualWidth > 0) info = MiddleStack.ActualWidth >= MiddleInfoWidth();
        MiddleInfo.Visibility = info ? Visibility.Visible : Visibility.Collapsed;
    }

    private void UpdateCoverGlow()
    {
        if (highContrastAppearance || !wideMediaApplied || Cover.Visibility != Visibility.Visible
            || Resources["Accent"] is not SolidColorBrush accent)
        {
            OpenPlayer.Effect = null;
            return;
        }
        if (OpenPlayer.Effect is DropShadowEffect existing && existing.Color == accent.Color) return;
        var glow = new DropShadowEffect { Color = accent.Color, BlurRadius = 30, ShadowDepth = 0, Opacity = .6 };
        glow.Freeze();
        OpenPlayer.Effect = glow;
    }

    private static System.Globalization.CultureInfo UiCulture =>
        System.Globalization.CultureInfo.GetCultureInfo(Loc.Language == UiLanguage.English ? "en-US" : "tr-TR");

    private bool IsDemoWithSession => IsDemo && trackSources > 0;

    private string MiddleInfoText()
    {
        // Öz testte sabit: görsel karşılaştırma saat ve işlemci yüküyle değişmesin.
        if (test) return "⚡ %100  ·  12:00";
        var parts = new System.Collections.Generic.List<string>();
        var power = System.Windows.Forms.SystemInformation.PowerStatus;
        if (!power.BatteryChargeStatus.HasFlag(System.Windows.Forms.BatteryChargeStatus.NoSystemBattery) && power.BatteryLifePercent is >= 0 and <= 1)
            parts.Add((power.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Online ? "⚡ " : "") + $"%{(int)Math.Round(power.BatteryLifePercent * 100)}");
        parts.Add(DateTime.Now.ToString(preferences.Clock24 ? "HH:mm" : "h:mm tt", UiCulture));
        return string.Join("  ·  ", parts);
    }

    private double MiddleInfoWidth() => TextWidth(MiddleInfo);

    private double TextWidth(TextBlock block)
    {
        var text = new FormattedText(block.Text, UiCulture, FlowDirection.LeftToRight,
            new Typeface(block.FontFamily, block.FontStyle, block.FontWeight, block.FontStretch),
            block.FontSize, Brushes.White, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        return text.Width + 4;
    }

    private void UpdateDash()
    {
        var now = test ? new DateTime(2026, 12, 10, 12, 0, 0) : DateTime.Now;
        DashClock.Text = now.ToString(preferences.Clock24 ? "HH:mm" : "h:mm", UiCulture);
        DashDate.Text = now.ToString("dddd, d MMMM", UiCulture);
        var power = System.Windows.Forms.SystemInformation.PowerStatus;
        DashBattery.Text = Loc.T("Pil") + " " + (test ? "%100 · " + Loc.T("şarjda") : power.BatteryChargeStatus.HasFlag(System.Windows.Forms.BatteryChargeStatus.NoSystemBattery) || power.BatteryLifePercent is < 0 or > 1
            ? Loc.T("AC güç")
            : $"%{(int)Math.Round(power.BatteryLifePercent * 100)}" + (power.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Online ? " · " + Loc.T("şarjda") : ""));
        var last = shelf.Entries.FirstOrDefault();
        DashClip.Text = last is null ? Loc.T("Pano boş") : last.Kind == ClipKind.File ? last.Preview : last.Text is { Length: > 0 } text ? text.ReplaceLineEndings(" ") : Loc.T("Görsel");
        if (DashLaunch.ItemTemplate is null) DashLaunch.ItemTemplate = QuickLaunch.ItemTemplate;
        if (!ReferenceEquals(DashLaunch.ItemsSource, QuickLaunch.ItemsSource)) DashLaunch.ItemsSource = QuickLaunch.ItemsSource;
        bool any = QuickLaunch.Items.Count > 0;
        // Kayıt kapalıyken “Pano boş” kartı yer kaplamaz; kısayollar tek sıraya yayılır.
        bool clip = preferences.ClipboardTabOn && (last is not null || preferences.CaptureClipboard);
        DashClipTile.Visibility = clip ? Visibility.Visible : Visibility.Collapsed;
        Grid.SetColumn(DashLaunchTile, clip ? 2 : 1);
        Grid.SetColumnSpan(DashLaunchTile, clip ? 1 : 2);
        DashLaunchTile.Width = clip ? DashLaunchWidth : double.NaN;
        DashTimer.IsHitTestVisible = DashTimer.Focusable = preferences.TimerTabOn;
        DashLaunch.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
        DashLaunchEmpty.Visibility = any ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>Yan yana beş kısayol (30) + iç ve dış boşluk: 10 yuva iki sıraya sığar.</summary>
    private const double DashLaunchWidth = 5 * 30 - 4 + 24;

    private void AddDashShortcut(object sender, RoutedEventArgs e)
    {
        edgeHover.Reset(waitForExit: true);
        if (!test) OpenSettings("launch");
    }

    private LiveActivity[]? renderedActivities;

    /// <summary>4) Sekme satırında etkinlik etiketleri (geniş adada); tıklanınca etkinliğin eylemi çalışır.</summary>
    private void RenderActivityStrip()
    {
        bool wide = wideMediaApplied;
        if (!ReferenceEquals(renderedActivities, orderedActivities))
        {
            renderedActivities = orderedActivities;
            ActivityStrip.Children.Clear();
            foreach (var activity in orderedActivities.Take(4))
            {
                string brush = activity.Tone switch { ActivityTone.Danger => "Danger", ActivityTone.Warning => "Warning", _ => "Accent" };
                var icon = new System.Windows.Shapes.Path
                {
                    Data = Glyphs.Parse(activity.Icon), Width = 10, Height = 10, Stretch = Stretch.Uniform, StrokeThickness = 1.6,
                    StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                    VerticalAlignment = VerticalAlignment.Center
                };
                icon.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, brush);
                var label = new TextBlock { Text = activity.Short, FontSize = 10.5, FontWeight = FontWeights.SemiBold, Margin = new Thickness(4, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
                label.SetResourceReference(TextBlock.ForegroundProperty, brush);
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                row.Children.Add(icon); row.Children.Add(label);
                var chip = new Border
                {
                    CornerRadius = new CornerRadius(8), Padding = new Thickness(6, 2, 7, 2), Margin = new Thickness(3, 0, 3, 0), Child = row,
                    ToolTip = activity.Detail, Cursor = activity.Click is null ? null : System.Windows.Input.Cursors.Hand
                };
                chip.SetResourceReference(Border.BackgroundProperty, "ControlFill");
                System.Windows.Automation.AutomationProperties.SetName(chip, FirstLine(activity.Detail));
                var click = activity.Click;
                if (click is not null) chip.MouseLeftButtonUp += (_, e) => { e.Handled = true; click(); };
                ActivityStrip.Children.Add(chip);
            }
        }
        bool mediaShown = MediaPane.Visibility == Visibility.Visible;
        ActivityStrip.Visibility = wide && mediaShown && ActivityStrip.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        // Medya sekmesinde “Medya” yazısı tekrar; yalnız diğer sekmelerde başlık kalır.
        if (wide) PaneTitle.Visibility = mediaShown ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>1) “⋯” menüsü: durdur, Müzik Radarı, sonraki kaynak ve hızlı başlat yuvaları.</summary>
    private void ShowMoreMenu(object sender, RoutedEventArgs e)
    {
        var menu = TrackMenu(new ContextMenu { PlacementTarget = MoreButton, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom });
        var stop = new MenuItem { Header = Loc.T("Durdur"), IsEnabled = Stop.IsEnabled };
        stop.Click += (_, _) => StopTrack(Stop, new RoutedEventArgs());
        menu.Items.Add(stop);
        AddPlaybackModes(menu);
        AddActivityMenu(menu);
        if (preferences.MusicRadarOn)
        {
            var radar = new MenuItem { Header = RadarAction };
            radar.Click += (_, _) => RadarClick(RadarButton, new RoutedEventArgs());
            menu.Items.Add(radar);
        }
        if (trackSources > 1)
        {
            var source = new MenuItem { Header = Loc.T("Sonraki medya kaynağı") + $" ({Source.Content})" };
            source.Click += (_, _) => NextSource(Source, new RoutedEventArgs());
            menu.Items.Add(source);
        }
        if (QuickLaunch.ItemsSource is System.Collections.IEnumerable rows && rows.Cast<object>().Any())
        {
            menu.Items.Add(new Separator());
            foreach (dynamic row in rows)
            {
                int index = row.Index;
                var item = new MenuItem { Header = (string)row.Label };
                item.Click += (_, _) => OpenShortcut(new Button { Tag = index }, new RoutedEventArgs());
                menu.Items.Add(item);
            }
        }
        menu.IsOpen = true;
    }

}
