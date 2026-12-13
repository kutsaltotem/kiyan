using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Threading;

namespace Kiyan;

public partial class CapsuleWindow
{
    private readonly IClipboard clipboard;
    private readonly ClipboardShelf shelf;
    private readonly DispatcherTimer clipTimer = new() { Interval = TimeSpan.FromMilliseconds(400) };
    private uint lastClipboardSequence;
    private Point dragOrigin;
    private ClipEntry? dragClip;

    private void ShowClipboard(object sender, RoutedEventArgs e) => SelectPane(ClipboardPane);

    private static readonly (string Label, string Icon)[] clipCategories =
    [
        ("Tümü", Glyphs.All), ("Metin", Glyphs.Text), ("Bağlantı", Glyphs.Link),
        ("Kod", Glyphs.Code), ("Renk", Glyphs.Palette), ("Görsel", Glyphs.Image), ("Dosya", Glyphs.Folder)
    ];

    private void InitializeClipChips()
    {
        for (int i = 0; i < clipCategories.Length; i++)
        {
            int index = i;
            var chip = new Button
            {
                Style = (Style)Resources["Chip"], Height = 22, Margin = new Thickness(0, 0, 4, 0),
                Padding = new Thickness(i == 0 ? 9 : 7, 0, i == 0 ? 9 : 2, 0),
                Content = i == 0 ? clipCategories[i].Label : null, ToolTip = clipCategories[i].Label
            };
            if (i > 0) Ui.SetIcon(chip, Glyphs.Parse(clipCategories[i].Icon));
            AutomationProperties.SetName(chip, Loc.T(clipCategories[i].Label) + Loc.T(" pano kayıtları"));
            chip.Click += (_, _) => ClipFilter.SelectedIndex = index;
            ClipChips.Children.Add(chip);
        }
        UpdateClipChips();
    }

    private void UpdateClipChips()
    {
        for (int i = 0; i < ClipChips.Children.Count; i++)
        {
            var chip = (Button)ClipChips.Children[i];
            bool selected = i == ClipFilter.SelectedIndex;
            chip.SetResourceReference(BackgroundProperty, selected ? "Accent" : "ControlFill");
            chip.SetResourceReference(ForegroundProperty, selected ? "AccentInk" : "Ink");
            AutomationProperties.SetItemStatus(chip, selected ? Loc.T("Seçili") : "");
        }
    }

    private void UpdateCapture()
    {
        bool capture = clipboard is WindowsClipboard && preferences.CaptureClipboard;
        clipTimer.IsEnabled = capture;
        if (capture) lastClipboardSequence = clipboard.Sequence;
        ClipMode.Text = capture ? Loc.T("Otomatik kayıt açık") : Loc.T("Otomatik kayıt kapalı");
        // Kapalıyken yazının kendisi de açar; kayıt varken boş raf düğmesi görünmez.
        ClipMode.ToolTip = preferences.CaptureClipboard ? null : Loc.T("Otomatik kaydı aç");
        ClipMode.Cursor = preferences.CaptureClipboard ? null : Cursors.Hand;
        if (ClipboardPane.IsVisible) RefreshClips();
    }

    private void EnableCapture(object sender, RoutedEventArgs e)
    {
        if (!preferences.CaptureClipboard) SetPreferences(preferences with { CaptureClipboard = true });
    }

    private void ClipModeClick(object sender, MouseButtonEventArgs e) => EnableCapture(sender, e);

    internal void PollClipboard()
    {
        uint sequence = clipboard.Sequence;
        if (sequence == 0 || sequence == lastClipboardSequence) return;
        TryClipboard(() =>
        {
            var items = clipboard.Read();
            if (sequence != clipboard.Sequence) return;
            if (items.Length > 0)
            {
                AddToShelf(items);
                if (expanded && ClipboardPane.IsVisible) RefreshClips();
            }
            lastClipboardSequence = sequence;
        }, "Pano kaydı alınamadı.");
    }

    /// <summary>Her kayıt rafın başına girer; ilk dosya en üstte kalsın diye sondan eklenir.</summary>
    private void AddToShelf(ClipEntry[] items)
    {
        for (int i = items.Length - 1; i >= 0; i--) shelf.Add(items[i]);
    }

    private void LoadClips()
    {
        ClipStatus.Text = "";
        TryClipboard(shelf.Reload, "Pano rafı okunamadı.");
        RefreshClips();
    }

    private void FilterClips(object sender, SelectionChangedEventArgs e)
    {
        if (ClipList is not null) RefreshClips();
    }

    private void RefreshClips()
    {
        UpdateClipChips();
        int filter = ClipFilter.SelectedIndex - 1;
        var selected = ClipList.SelectedItem as ClipEntry;
        string query = ClipSearch.Text.Trim();
        var visible = shelf.Entries.Where(item => (filter < 0 || (int)item.Kind == filter)
            && item.MatchesSearch(query)).ToList();
        ClipList.ItemsSource = visible;
        ClipList.SelectedItem = selected is null ? null : visible.Find(selected.Matches);
        ClipClear.IsEnabled = shelf.Entries.Count != 0 || (clipboard is WindowsClipboard && File.Exists(ClipboardShelf.LocalPath));
        string unit = visible.Count == 1 && Loc.Language == UiLanguage.English ? "item" : Loc.T("kayıt");
        ClipCount.Text = $"{visible.Count} {unit}" + (filter >= 0 || query.Length > 0 ? $" · {shelf.Entries.Count} {Loc.T("toplam")}" : "");
        ClipEmpty.Visibility = visible.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        ClipEmpty.Text = shelf.Entries.Count > 0 ? Loc.T("Bu filtrede kayıt yok")
            : preferences.CaptureClipboard ? Loc.T("Henüz kayıt yok · bir şey kopyalayınca burada görünür")
            : Loc.T("Kopyaladıkların kaydedilmiyor, otomatik kayıt kapalı");
        ClipEnable.Visibility = shelf.Entries.Count == 0 && !preferences.CaptureClipboard ? Visibility.Visible : Visibility.Collapsed;
        UpdateClipButtons();
    }

    private void ClipSelectionChanged(object sender, SelectionChangedEventArgs e) => UpdateClipButtons();

    private void UpdateClipButtons()
    {
        if (ClipCopy is null || ClipRemove is null) return;
        ClipCopy.IsEnabled = ClipRemove.IsEnabled = ClipPin.IsEnabled = ClipList.SelectedItem is ClipEntry;
        ClipOcr.Visibility = ClipList.SelectedItem is ClipEntry { Kind: ClipKind.Image } ? Visibility.Visible : Visibility.Collapsed;
        ClipOcr.IsEnabled = true;
        ClipQr.Visibility = ClipList.SelectedItem is ClipEntry { Kind: ClipKind.Link } ? Visibility.Visible : Visibility.Collapsed;
        ClipQrView.Visibility = Visibility.Collapsed;
        bool pinnedSelection = ClipList.SelectedItem is ClipEntry { Pinned: true };
        ClipPin.SetResourceReference(BackgroundProperty, pinnedSelection ? "Accent" : "ControlFill");
        ClipPin.SetResourceReference(ForegroundProperty, pinnedSelection ? "AccentInk" : "Ink");
    }

    private void AddClip(object sender, RoutedEventArgs e) => TryClipboard(() =>
    {
        uint sequence = clipboard.Sequence;
        var items = clipboard.Read();
        if (sequence != clipboard.Sequence) { ClipStatus.Text = Loc.T("Pano değişti. Tekrar dene."); return; }
        if (items.Length == 0) { ClipStatus.Text = Loc.T("Panoda kaydedilebilen içerik yok."); return; }
        AddToShelf(items);
        lastClipboardSequence = sequence;
        RevealAddedClip(items[0], "Rafa eklendi.");
    }, "Pano kaydı alınamadı.");

    private void RevealAddedClip(ClipEntry item, string message)
    {
        var added = shelf.Entries.FirstOrDefault(item.Matches);
        if (added is null)
        {
            RefreshClips();
            ClipList.SelectedItem = null;
            ClipStatus.Text = Loc.T("Rafta yer yok. Bir kaydın sabitlemesini kaldır.");
            return;
        }

        ClipFilter.SelectedIndex = 0;
        RefreshClips();
        if (!ClipList.Items.Contains(added)) ClipSearch.Clear();
        ClipList.SelectedItem = added;
        ClipList.ScrollIntoView(added);
        ClipStatus.Text = Loc.T(message);
    }

    private void CopyClip(object sender, RoutedEventArgs e)
    {
        if (ClipList.SelectedItem is not ClipEntry item) return;
        TryClipboard(() =>
        {
            clipboard.Write(item);
            lastClipboardSequence = clipboard.Sequence;
            ClipStatus.Text = Loc.T("Panoya kopyalandı.");
        }, "Windows panosuna kopyalanamadı.");
    }

    private void RemoveClip(object sender, RoutedEventArgs e)
    {
        if (ClipList.SelectedItem is not ClipEntry item) return;
        TryClipboard(() => { shelf.Remove(item); RefreshClips(); ClipStatus.Text = Loc.T("Kayıt silindi."); }, Loc.T("Kayıt silinemedi."));
    }

    private void SearchClips(object sender, TextChangedEventArgs e) { if (ClipList is not null) RefreshClips(); }

    private void ToggleClipSearch(object sender, RoutedEventArgs e)
    {
        bool open = ClipSearch.Visibility != Visibility.Visible;
        ClipSearch.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        ClipSearchToggle.SetResourceReference(BackgroundProperty, open ? "Selected" : "ControlFill");
        if (!open) ClipSearch.Clear();
        else if (keyboardMode) ClipSearch.Focus();
        else if (!test) { Native.AllowActivation(handle, true); Activate(); ClipSearch.Focus(); }
    }

    private void PinClip(object sender, RoutedEventArgs e)
    {
        if (ClipList.SelectedItem is not ClipEntry item) return;
        TryClipboard(() =>
        {
            shelf.TogglePin(item);
            RefreshClips();
            ClipList.SelectedItem = shelf.Entries.FirstOrDefault(item.Matches);
            ClipStatus.Text = item.Pinned ? Loc.T("Sabitleme kaldırıldı.") : Loc.T("Sabitlendi.");
        }, "Kayıt sabitlenemedi.");
    }

    internal void ClearClipShelf() => ClearClips(this, new RoutedEventArgs());

    private void ClearClips(object sender, RoutedEventArgs e) =>
        TryClipboard(() => { shelf.Clear(); RefreshClips(); ClipStatus.Text = Loc.T("Raf temizlendi."); }, Loc.T("Raf temizlenemedi."));

    private void StartClipDrag(object sender, MouseButtonEventArgs e)
    {
        dragOrigin = e.GetPosition(ClipList);
        dragClip = ItemsControl.ContainerFromElement(ClipList, e.OriginalSource as DependencyObject) is ListBoxItem row
            ? row.DataContext as ClipEntry : null;
    }

    private void MoveClip(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || dragClip is not { } item) return;
        var distance = e.GetPosition(ClipList) - dragOrigin;
        if (Math.Abs(distance.X) < SystemParameters.MinimumHorizontalDragDistance
            && Math.Abs(distance.Y) < SystemParameters.MinimumVerticalDragDistance) return;
        dragClip = null;
        edgeHover.Reset(waitForExit: true);
        TryClipboard(() => DragDrop.DoDragDrop(ClipList, WindowsClipboard.ToDataObject(item), DragDropEffects.Copy),
            "İçerik sürüklenemedi.");
    }

    private bool TryClipboard(Action action, string message)
    {
        try { action(); return true; }
        catch (Exception error) when (error is ExternalException or IOException or UnauthorizedAccessException
            or InvalidDataException or CryptographicException or JsonException or NotSupportedException or InvalidOperationException)
        {
            ClipStatus.Text = Loc.T(message);
            return false;
        }
    }
}
