using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace Kiyan;

internal enum UiLanguage { Turkish, English }

/// <summary>Arayüz dili. Türkçe kaynak metinleri İngilizce sözlükten çevirir; eksik çeviride Türkçe kalır.</summary>
internal static partial class Loc
{
    internal static UiLanguage Language { get; set; } = UiLanguage.Turkish;
    internal static HashSet<string>? Missing { get; set; }
    internal static System.Globalization.CultureInfo Culture => System.Globalization.CultureInfo.GetCultureInfo(Language == UiLanguage.English ? "en-US" : "tr-TR");

    internal static string T(string text)
    {
        if (Language == UiLanguage.Turkish || string.IsNullOrWhiteSpace(text)) return text;
        if (English.TryGetValue(text, out var translated)) return translated;
        // Sondaki "…" veya ":" gibi ekleri koruyarak dene.
        foreach (string suffix in new[] { "…", ":", "." })
            if (text.EndsWith(suffix) && English.TryGetValue(text[..^suffix.Length], out var core)) return core + suffix;
        Missing?.Add(text);
        return text;
    }

    /// <summary>Statik arayüz ağacındaki metinleri bir kez çevirir.</summary>
    internal static void Apply(DependencyObject root)
    {
        if (Language == UiLanguage.Turkish) return;
        var seen = new HashSet<DependencyObject>();
        Walk(root);

        void Walk(DependencyObject node)
        {
            if (!seen.Add(node)) return;
            switch (node)
            {
                case TextBlock text when text.Inlines.Count <= 1 && BindingOperationsHas(text, TextBlock.TextProperty) == false:
                    text.Text = T(text.Text);
                    break;
                case HeaderedItemsControl headered when headered.Header is string header:
                    headered.Header = T(header);
                    break;
                case ContentControl content when content.Content is string value && BindingOperationsHas(content, ContentControl.ContentProperty) == false:
                    content.Content = T(value);
                    break;
            }
            if (node is FrameworkElement element)
            {
                if (element.ToolTip is string tip) element.ToolTip = T(tip);
                string name = AutomationProperties.GetName(element);
                if (name.Length > 0 && !System.Windows.Data.BindingOperations.IsDataBound(element, AutomationProperties.NameProperty))
                    AutomationProperties.SetName(element, T(name));
            }
            foreach (object child in LogicalTreeHelper.GetChildren(node))
                if (child is DependencyObject dependency) Walk(dependency);
            if (node is Visual or System.Windows.Media.Media3D.Visual3D)
                for (int i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++) Walk(VisualTreeHelper.GetChild(node, i));
        }
    }

    /// <summary>Geliştirme aracı: İngilizce modda tüm arayüzü oluşturup çevirisi eksik metinleri dosyaya yazar.</summary>
    internal static async System.Threading.Tasks.Task DumpAsync(string file)
    {
        Language = UiLanguage.English;
        Missing = [];
        var window = new CapsuleWindow(new DemoMedia(), test: true);
        window.Show();
        await window.RefreshAsync();
        Apply(window);
        var menu = window.BuildOptionsMenu(window.Options, IntPtr.Zero);
        Apply(menu);
        foreach (var item in menu.Items.OfType<MenuItem>()) Apply(item);
        var settings = new SettingsWindow(new SettingsHost(window)) { ShowActivated = false, Left = -20000, Top = -20000,
            WindowStartupLocation = WindowStartupLocation.Manual };
        settings.Show();
        foreach (string id in new[] { "position", "monitors", "interaction", "appearance", "tabs", "clock", "taskbar", "clipboard", "launch", "text", "language", "about" })
        {
            settings.ShowPage(id);
            settings.UpdateLayout();
            await System.Threading.Tasks.Task.Delay(20);
        }
        var welcome = new WelcomeWindow(() => { }, () => { });
        foreach (string state in new[] { "Hazır", "Sürüyor", "Duraklatıldı", "Süre doldu", "Başlat", "Sürdür", "Duraklat", "Oynat", "Sabit", "Sabitle",
            "Sesi aç", "Sessize al", "Otomatik kayıt açık", "Otomatik kayıt kapalı", "Oturum yok", "Kaynak", "Etkin medya yok",
            "Bir oynatıcıda müzik veya video başlat", "Windows medya oturumu", "Medya oynatılıyor", "METİN", "BAĞLANTI", "KOD", "RENK", "GÖRSEL" })
            T(state);
        settings.Close();
        window.Close();
        System.IO.File.WriteAllLines(file, Missing.OrderBy(x => x, StringComparer.Ordinal));
    }

    private static bool BindingOperationsHas(DependencyObject target, DependencyProperty property) =>
        System.Windows.Data.BindingOperations.IsDataBound(target, property);
}
