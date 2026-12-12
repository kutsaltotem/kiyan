using System.Windows;
using System.Windows.Controls;

namespace Kiyan;

/// <summary>
/// Üst/alt kenarda medya sekmesi için tek satırlık geniş ada: kapak, başlık, ekolayzer, kaynak rozeti, hızlı uygulamalar,
/// oynatma denetimleri ve ayarlar tek sırada; zaman çizgisi altta tam genişlikte.
/// </summary>
public partial class CapsuleWindow
{
    private bool? mediaWide;
    private bool wideFits = true;

    internal void FitWorkspace(int availablePixels, double dpiScale)
    {
        if (availablePixels <= 0) return;
        bool wasWide = WideIsland;
        wideFits = DockLayout.FitsWide(availablePixels, dpiScale, UiScale);
        if (wasWide == WideIsland) return;
        if (expanded) SnapToLayout();
        else ApplyMediaArrangement();
    }

    /// <summary>Üst/alt kenarda geniş ada düzeni (Dynamic Edge yatay düzeni).</summary>
    internal bool WideIsland => wideFits && preferences.WideIsland && preferences.Edge is DockEdge.Top or DockEdge.Bottom;
    internal bool WideMedia => WideIsland && MediaPane.Visibility == Visibility.Visible;

    /// <summary>Geniş adada açık sekmenin boyutu; kart düzeninde null.</summary>
    internal Size? WideSize()
    {
        if (!WideIsland) return null;
        if (TimerPane.Visibility == Visibility.Visible) return new(DockLayout.WideTimerWidth, DockLayout.WideTimerHeight);
        if (ClipboardPane.Visibility == Visibility.Visible) return new(DockLayout.WideClipWidth, DockLayout.WideClipHeight);
        if (ShortcutsPane.Visibility == Visibility.Visible) return new(DockLayout.WideLaunchWidth, DockLayout.WideLaunchHeight);
        return new(DockLayout.WideWidth, DockLayout.WideHeight);
    }

    internal double ExpectedExpandedWidth => WideSize()?.Width ?? DockLayout.ExpandedWidth;
    internal double ExpectedExpandedHeight => WideSize()?.Height ?? DockLayout.ExpandedHeight;

    private DockLayout CurrentLayout() =>
        DockLayout.For(preferences.Edge, preferences.Shape, expanded, ThinNow, noticeText is not null, expanded ? WideSize() : null);

    private void ApplyMediaArrangement()
    {
        bool wide = WideIsland;
        if (mediaWide == wide) { UpdatePaneTitle(); return; }
        ApplyPaneArrangement(wide);
        mediaWide = wide;
        PaneTitle.Visibility = wide ? Visibility.Visible : Visibility.Collapsed;
        TabStrip.HorizontalAlignment = wide ? HorizontalAlignment.Left : HorizontalAlignment.Center;
        TabStrip.Margin = wide ? new Thickness(4, 0, 0, 0) : new Thickness(0);
        UpdatePaneTitle();
        if (wide)
        {
            MediaRow0.Height = new GridLength(54);
            MediaRow1.Height = new GridLength(30);
            MediaRow2.Height = new GridLength(0);
            MediaRow3.Height = new GridLength(0);
            Place(OpenPlayer, 0, 0);
            Place(TitleBlock, 0, 1);
            Place(InfoRow, 0, 2);
            Place(ControlRow, 0, 3);
            Place(TimelineRow, 1, 0, 5);
            Place(AudioPane, 1, 0, 5);
            Grid.SetRowSpan(AudioPane, 1);
            InfoRow.Margin = new Thickness(4, 0, 6, 0);
            // Dynamic Edge sırası: ekolayzer → kaynak rozeti; … sonraki → durdur; ses → sabitle → ayarlar.
            if (RadarButton.Parent is UIElement meter) Grid.SetColumn(meter, 0);
            Grid.SetColumn(Source, 2);
            Source.Margin = new Thickness(6, 0, 0, 0);
            PlaybackGroup.Children.Remove(Stop);
            PlaybackGroup.Children.Add(Stop);
            MediaPane.Children.Remove(PinPanel);
            RightGroup.Children.Insert(1, PinPanel);
            PinPanel.Margin = new Thickness(0, 0, 5, 0);
            ControlRow.ColumnDefinitions.Clear();
            for (int i = 0; i < 3; i++) ControlRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(QuickLaunch, 0);
            Grid.SetColumn(PlaybackGroup, 1);
            Grid.SetColumn(ToolsPlate, 2);
            QuickLaunch.Margin = new Thickness(0, 0, 6, 0);
            PlaybackGroup.Margin = new Thickness(0, 0, 6, 0);
            Stop.Visibility = Visibility.Visible;
            Stop.Margin = new Thickness(6, 0, 0, 0);
            Stop.SetResourceReference(BackgroundProperty, "DangerFill");
            Stop.SetResourceReference(ForegroundProperty, "Danger");
            Stop.Padding = new Thickness(9);
        }
        else
        {
            MediaRow0.Height = new GridLength(54);
            MediaRow1.Height = new GridLength(32);
            MediaRow2.Height = new GridLength(40);
            MediaRow3.Height = new GridLength(1, GridUnitType.Star);
            if (PinPanel.Parent == RightGroup) { RightGroup.Children.Remove(PinPanel); MediaPane.Children.Add(PinPanel); }
            if (RadarButton.Parent is UIElement meter) Grid.SetColumn(meter, 2);
            Grid.SetColumn(Source, 0);
            Source.ClearValue(MarginProperty);
            PlaybackGroup.Children.Remove(Stop);
            PlaybackGroup.Children.Insert(0, Stop);
            Place(OpenPlayer, 0, 0);
            Place(TitleBlock, 0, 1);
            Place(PinPanel, 0, 2);
            Place(InfoRow, 1, 0, 3);
            Place(TimelineRow, 2, 0, 3);
            Place(ControlRow, 3, 0, 3);
            Place(AudioPane, 1, 0, 3);
            Grid.SetRowSpan(AudioPane, 2);
            InfoRow.Margin = new Thickness(0);
            PinPanel.Margin = new Thickness(0);
            ControlRow.ColumnDefinitions.Clear();
            Grid.SetColumn(QuickLaunch, 0);
            Grid.SetColumn(PlaybackGroup, 0);
            Grid.SetColumn(ToolsPlate, 0);
            QuickLaunch.Margin = PlaybackGroup.Margin = new Thickness(0);
            Stop.Visibility = Visibility.Collapsed;
            Stop.ClearValue(BackgroundProperty);
            Stop.ClearValue(ForegroundProperty);
            Stop.ClearValue(PaddingProperty);
            Stop.ClearValue(MarginProperty);
        }
        // 2.3 sade geniş düzen: yukarıdaki genel yerleşimin üzerine en son uygulanır.
        ApplyWideMedia(wide);

        static void Place(UIElement element, int row, int column, int span = 1)
        {
            Grid.SetRow(element, row);
            Grid.SetColumn(element, column);
            Grid.SetColumnSpan(element, span);
        }
    }

    private Style? clipRowStyle;
    private ItemsPanelTemplate? clipListPanel;

    /// <summary>Zamanlayıcı, pano ve Hızlı Başlat sekmelerinin geniş (tek satır / yatay kart) düzeni.</summary>
    private void ApplyPaneArrangement(bool wide)
    {
        // Zamanlayıcı: süre · hazır süreler · düğmeler tek satırda
        TimerControls.ColumnDefinitions.Clear();
        if (wide)
        {
            TimerControls.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            TimerControls.ColumnDefinitions.Add(new ColumnDefinition());
            TimerControls.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        }
        TimerControls.RowDefinitions[0].Height = wide ? new GridLength(1, GridUnitType.Star) : new GridLength(44);
        TimerControls.RowDefinitions[1].Height = wide ? new GridLength(0) : new GridLength(30);
        TimerControls.RowDefinitions[2].Height = wide ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
        Grid.SetRow(PresetHost, wide ? 0 : 1);
        Grid.SetColumn(PresetHost, wide ? 1 : 0);
        Grid.SetRow(TimerButtons, wide ? 0 : 2);
        Grid.SetColumn(TimerButtons, wide ? 2 : 0);
        TimerTime.HorizontalAlignment = wide ? HorizontalAlignment.Left : HorizontalAlignment.Center;
        PresetRow.HorizontalAlignment = wide ? HorizontalAlignment.Left : HorizontalAlignment.Center;
        PresetHost.Margin = wide ? new Thickness(16, 0, 8, 0) : new Thickness(0);
        PresetHost.Height = wide ? 40 : double.NaN;

        // Pano: yatay kaydırılan kartlar
        clipRowStyle ??= ClipList.ItemContainerStyle;
        clipListPanel ??= ClipList.ItemsPanel;
        clipDefaultTemplate ??= ClipList.ItemTemplate;
        if (wide)
        {
            var card = new Style(typeof(ListBoxItem), clipRowStyle);
            card.Setters.Add(new Setter(MarginProperty, new Thickness(0, 0, 8, 0)));
            card.Setters.Add(new Setter(VerticalContentAlignmentProperty, VerticalAlignment.Stretch));
            ClipList.ItemContainerStyle = card;
            ClipList.ItemsPanel = (ItemsPanelTemplate)Resources["ClipRowPanel"];
            ClipList.ItemTemplate = (DataTemplate)Resources["ClipCard"];
            ScrollViewer.SetHorizontalScrollBarVisibility(ClipList, ScrollBarVisibility.Hidden);
            ScrollViewer.SetVerticalScrollBarVisibility(ClipList, ScrollBarVisibility.Disabled);
            ScrollViewer.SetCanContentScroll(ClipList, false);
            ClipList.Margin = new Thickness(0, 6, 0, 0);
        }
        else if (clipDefaultTemplate is not null)
        {
            ClipList.ItemContainerStyle = clipRowStyle;
            ClipList.ItemsPanel = clipListPanel;
            ClipList.ItemTemplate = clipDefaultTemplate;
            ScrollViewer.SetHorizontalScrollBarVisibility(ClipList, ScrollBarVisibility.Disabled);
            ScrollViewer.SetVerticalScrollBarVisibility(ClipList, ScrollBarVisibility.Hidden);
            ClipList.ClearValue(ScrollViewer.CanContentScrollProperty);
            ClipList.Margin = new Thickness(0);
        }
        ClipChips.HorizontalAlignment = wide ? HorizontalAlignment.Left : HorizontalAlignment.Center;

        // Hızlı Başlat: simgeler tek sırada
        ShortcutList.Tag = wide ? 900.0 : 300.0;
        ShortcutList.HorizontalAlignment = wide ? HorizontalAlignment.Left : HorizontalAlignment.Center;
    }

    private DataTemplate? clipDefaultTemplate;

    private void ClipWheel(object sender, System.Windows.Input.MouseWheelEventArgs e)
    {
        if (!WideIsland || e.Delta == 0) return;
        var viewer = FindScroller(ClipList);
        if (viewer is null) return;
        viewer.ScrollToHorizontalOffset(viewer.HorizontalOffset - e.Delta);
        e.Handled = true;

        static ScrollViewer? FindScroller(DependencyObject root)
        {
            if (root is ScrollViewer found) return found;
            for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(root); i++)
                if (FindScroller(System.Windows.Media.VisualTreeHelper.GetChild(root, i)) is { } child) return child;
            return null;
        }
    }

    private void UpdatePaneTitle()
    {
        foreach (var (tab, pane) in workspace)
            if (pane.Visibility == Visibility.Visible && tab.Tag is TabVisual visual) PaneTitle.Text = visual.Label;
        RenderActivityStrip();
        UpdateWideExtras();
    }

    /// <summary>Sekme değişince geniş ve kart düzeni arasında boyutu yumuşakça değiştirir.</summary>
    private void ResizeForPane()
    {
        ApplyMediaArrangement();
        if (!expanded) return;
        var layout = ApplyLayout();
        Animate(WidthProperty, layout.Width, 200);
        Animate(HeightProperty, layout.Height, 200);
    }
}
