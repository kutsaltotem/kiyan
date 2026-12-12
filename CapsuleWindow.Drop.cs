using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation.Peers;

namespace Kiyan;

/// <summary>Adaya sürüklenen dosyaları seçili klasöre kopyalayan bırakma alanı.</summary>
public partial class CapsuleWindow
{
    // Seçili sürücü çıkarıldığında dosyaları başka bir klasöre yönlendirme.
    internal string DropFolder => preferences.DropFolder ?? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

    private static string FolderLabel(string folder)
    {
        string name = Path.GetFileName(Path.TrimEndingDirectorySeparator(folder));
        return string.IsNullOrEmpty(name) ? folder : name;
    }

    private static string[] DraggedFiles(DragEventArgs e) =>
        e.Data.GetDataPresent(DataFormats.FileDrop) && e.Data.GetData(DataFormats.FileDrop) is string[] files ? files : [];

    private void DropEnter(object sender, DragEventArgs e)
    {
        DropOver(sender, e);
        if (e.Effects == DragDropEffects.Copy && !expanded)
            ShowNotice(Glyphs.Folder, Loc.T("Bırak · ") + (preferences.DropToTray ? Loc.T("Dosya Tepsisi")
                : FolderLabel(DropFolder)), milliseconds: 4000);
    }

    private void DropOver(object sender, DragEventArgs e)
    {
        bool files = DraggedFiles(e).Length > 0;
        e.Effects = files ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void DropLeave(object sender, DragEventArgs e) { if (noticeText?.StartsWith(Loc.T("Bırak · "), StringComparison.Ordinal) == true) ClearNotice(); }

    internal int KeepFiles(string[] files)
    {
        int kept = 0;
        foreach (var file in files)
        {
            if (ClipEntry.FromFile(file) is not { } entry) continue;
            if (!TryClipboard(() => shelf.Add(entry), "Pano kaydı alınamadı.")) break;
            if (shelf.Entries.Any(entry.Matches)) kept++;
        }
        return kept;
    }

    private async void DropFiles(object sender, DragEventArgs e)
    {
        var files = DraggedFiles(e);
        if (files.Length == 0) return;
        e.Handled = true;
        if (preferences.DropToTray)
        {
            // Dosya Tepsisi: kopyalamadan tut; panodan / raftan başka uygulamaya sürüklenebilir.
            int kept = KeepFiles(files);
            RefreshClips();
            string held = kept == 0 ? Loc.T("Dosya tepsiye alınamadı") : $"{kept} " + Loc.T("dosya tepside");
            if (expanded) ClipStatus.Text = held;
            else ShowNotice(Glyphs.Folder, held + Loc.T(" · tıkla: aç"), milliseconds: 3000, onClick: () =>
            {
                SelectPane(ClipboardPane);
                ClipFilter.SelectedIndex = (int)ClipKind.File + 1;
            });
            return;
        }
        string target = DropFolder;
        var (copied, skipped) = await Task.Run(() => CopyInto(files, target));
        if (closing) return;
        string message = copied == 0 ? Loc.T("Dosya kopyalanamadı") : $"{copied} " + Loc.T("dosya kaydedildi")
            + (skipped > 0 ? $" · {skipped} " + Loc.T("atlandı") : "");
        ShowCopyResult(message + " · " + FolderLabel(target));
    }

    private int copyNotice;
    internal async void ShowCopyResult(string message)
    {
        if (!expanded) { ShowNotice(Glyphs.Folder, message, milliseconds: 3500); return; }
        int current = ++copyNotice;
        DropStatus.Text = message;
        DropStatus.Visibility = Visibility.Visible;
        UIElementAutomationPeer.FromElement(DropStatus)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        await Task.Delay(3500);
        if (!closing && current == copyNotice) DropStatus.Visibility = Visibility.Collapsed;
    }

    internal static (int Copied, int Skipped) CopyInto(string[] files, string target)
    {
        if (!Path.IsPathFullyQualified(target) || !Directory.Exists(target)) return (0, files.Length);
        int copied = 0, skipped = 0;
        foreach (string file in files)
        {
            try
            {
                if (!File.Exists(file)) { skipped++; continue; }
                string name = Path.GetFileNameWithoutExtension(file), extension = Path.GetExtension(file);
                for (int n = 1; ; n++)
                {
                    string destination = Path.Combine(target, n == 1 ? name + extension : $"{name} ({n}){extension}");
                    if (Path.Exists(destination)) continue;
                    try
                    {
                        File.Copy(file, destination, overwrite: false);
                        copied++;
                        break;
                    }
                    // Kontrolden sonra başka bir bırakma aynı adı almış olabilir.
                    // Yalnız ad çakışmasında ilerle (ERROR_FILE_EXISTS, ERROR_ALREADY_EXISTS, EEXIST).
                    catch (IOException error) when (error.HResult is unchecked((int)0x80070050)
                        or unchecked((int)0x800700B7) or 17 && Path.Exists(destination)) { }
                }
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or NotSupportedException) { skipped++; }
        }
        return (copied, skipped);
    }
}
