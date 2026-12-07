using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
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

    private void UpdateCapture()
    {
        bool capture = clipboard is WindowsClipboard && preferences.CaptureClipboard;
        clipTimer.IsEnabled = capture;
        if (capture) lastClipboardSequence = clipboard.Sequence;
        ClipMode.Text = capture ? "Otomatik kayıt açık" : "Otomatik kayıt kapalı";
    }

    internal void PollClipboard()
    {
        uint sequence = clipboard.Sequence;
        if (sequence == 0 || sequence == lastClipboardSequence) return;
        TryClipboard(() =>
        {
            var item = clipboard.Read();
            if (sequence != clipboard.Sequence) return;
            if (item is not null)
            {
                shelf.Add(item);
                if (expanded && ClipboardPane.IsVisible) RefreshClips();
            }
            lastClipboardSequence = sequence;
        }, "Pano kaydı alınamadı.");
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
        int filter = ClipFilter.SelectedIndex - 1;
        var selected = ClipList.SelectedItem as ClipEntry;
        var visible = shelf.Entries.Where(item => filter < 0 || (int)item.Kind == filter).ToList();
        ClipList.ItemsSource = visible;
        ClipList.SelectedItem = selected is null ? null : visible.Find(selected.Matches);
        ClipClear.IsEnabled = shelf.Entries.Count != 0 || (clipboard is WindowsClipboard && File.Exists(ClipboardShelf.LocalPath));
        UpdateClipButtons();
    }

    private void ClipSelectionChanged(object sender, SelectionChangedEventArgs e) => UpdateClipButtons();

    private void UpdateClipButtons()
    {
        if (ClipCopy is null || ClipRemove is null) return;
        ClipCopy.IsEnabled = ClipRemove.IsEnabled = ClipList.SelectedItem is ClipEntry;
    }

    private void AddClip(object sender, RoutedEventArgs e) => TryClipboard(() =>
    {
        uint sequence = clipboard.Sequence;
        var item = clipboard.Read();
        if (sequence != clipboard.Sequence) { ClipStatus.Text = "Pano değişti. Tekrar dene."; return; }
        if (item is null) { ClipStatus.Text = "Panoda kaydedilebilen içerik yok."; return; }
        shelf.Add(item);
        lastClipboardSequence = sequence;
        ClipFilter.SelectedIndex = 0;
        RefreshClips();
        ClipList.SelectedIndex = 0;
        ClipStatus.Text = "Rafa eklendi.";
    }, "Pano kaydı alınamadı.");

    private void CopyClip(object sender, RoutedEventArgs e)
    {
        if (ClipList.SelectedItem is not ClipEntry item) return;
        TryClipboard(() =>
        {
            clipboard.Write(item);
            lastClipboardSequence = clipboard.Sequence;
            ClipStatus.Text = "Panoya kopyalandı.";
        }, "Windows panosuna kopyalanamadı.");
    }

    private void RemoveClip(object sender, RoutedEventArgs e)
    {
        if (ClipList.SelectedItem is not ClipEntry item) return;
        TryClipboard(() => { shelf.Remove(item); RefreshClips(); ClipStatus.Text = "Kayıt silindi."; }, "Kayıt silinemedi.");
    }

    private void ClearClips(object sender, RoutedEventArgs e) =>
        TryClipboard(() => { shelf.Clear(); RefreshClips(); ClipStatus.Text = "Raf temizlendi."; }, "Raf temizlenemedi.");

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

    private void TryClipboard(Action action, string message)
    {
        try { action(); }
        catch (Exception error) when (error is ExternalException or IOException or UnauthorizedAccessException
            or CryptographicException or JsonException or NotSupportedException or InvalidOperationException)
        {
            ClipStatus.Text = message;
        }
    }
}
