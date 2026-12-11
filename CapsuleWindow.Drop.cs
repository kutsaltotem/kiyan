using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;

namespace Kiyan;

/// <summary>Adaya sürüklenen dosyaları seçili klasöre kopyalayan bırakma alanı.</summary>
public partial class CapsuleWindow
{
    internal string DropFolder => preferences.DropFolder is { Length: > 0 } folder && Directory.Exists(folder)
        ? folder : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

    private static string[] DraggedFiles(DragEventArgs e) =>
        e.Data.GetDataPresent(DataFormats.FileDrop) && e.Data.GetData(DataFormats.FileDrop) is string[] files ? files : [];

    private void DropEnter(object sender, DragEventArgs e)
    {
        DropOver(sender, e);
        if (e.Effects == DragDropEffects.Copy && !expanded)
            ShowNotice(Glyphs.Folder, Loc.T("Bırak · ") + (preferences.DropToTray ? Loc.T("Dosya Tepsisi")
                : Path.GetFileName(Path.TrimEndingDirectorySeparator(DropFolder))), milliseconds: 4000);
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
        string message = copied == 0 ? Loc.T("Dosya kopyalanamadı") : $"{copied} " + Loc.T("dosya kaydedildi") + (skipped > 0 ? $" · {skipped} " + Loc.T("atlandı") : "");
        if (expanded) TrackDetail.Text = message + " → " + target;
        else ShowNotice(Glyphs.Folder, message, milliseconds: 2600);
    }

    internal static (int Copied, int Skipped) CopyInto(string[] files, string target)
    {
        int copied = 0, skipped = 0;
        foreach (string file in files)
        {
            try
            {
                if (!File.Exists(file)) { skipped++; continue; }
                string name = Path.GetFileNameWithoutExtension(file), extension = Path.GetExtension(file);
                string destination = Path.Combine(target, name + extension);
                for (int n = 2; File.Exists(destination); n++) destination = Path.Combine(target, $"{name} ({n}){extension}");
                File.Copy(file, destination);
                copied++;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or NotSupportedException) { skipped++; }
        }
        return (copied, skipped);
    }
}
