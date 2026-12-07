using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;

namespace Kiyan;

internal static class SettingsMenuSearch
{
    private static readonly CompareInfo TextComparison = CultureInfo.InvariantCulture.CompareInfo;
    private const CompareOptions SearchOptions = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;

    internal static TextBox Attach(ContextMenu menu)
    {
        var roots = menu.Items.OfType<MenuItem>().Select(item => ReadEntry(item, "")).ToArray();
        var separators = menu.Items.OfType<Separator>().ToArray();
        var field = new TextBox { MinWidth = 196, MaxLength = 100, Padding = new Thickness(6, 3, 6, 3) };
        AutomationProperties.SetName(field, "Ayar ara");
        var content = new StackPanel { Margin = new Thickness(3, 3, 6, 4) };
        content.Children.Add(new TextBlock { Text = "Ayar ara", Margin = new Thickness(0, 0, 0, 3) });
        content.Children.Add(field);
        var search = new MenuItem { Header = content, StaysOpenOnClick = true, Focusable = false };
        KeyboardNavigation.SetTabNavigation(search, KeyboardNavigationMode.Local);
        var noResults = new MenuItem { Header = "Eşleşen ayar yok", IsEnabled = false, Visibility = Visibility.Collapsed };
        AutomationProperties.SetLiveSetting(noResults, AutomationLiveSetting.Polite);
        menu.Items.Insert(0, search);
        menu.Items.Add(noResults);

        field.TextChanged += (_, _) =>
        {
            string[] terms = Normalize(field.Text).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            bool found = false;
            foreach (var root in roots)
                found |= Filter(root, terms);
            foreach (var separator in separators)
                separator.Visibility = terms.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            noResults.Visibility = found || terms.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        };
        field.PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape || field.Text.Length == 0) return;
            field.Clear();
            e.Handled = true;
        };
        return field;
    }

    private static Entry ReadEntry(MenuItem item, string parentPath)
    {
        string path = item.Header is string label ? $"{parentPath} {Normalize(label)}" : parentPath;
        return new Entry(item, path, item.Visibility,
            item.Items.OfType<MenuItem>().Select(child => ReadEntry(child, path)).ToArray());
    }

    private static bool Filter(Entry entry, string[] terms)
    {
        bool matched = terms.All(term => TextComparison.IndexOf(entry.Path, term, SearchOptions) >= 0);
        foreach (var child in entry.Children)
            matched |= Filter(child, terms);
        entry.Item.Visibility = matched ? entry.OriginalVisibility : Visibility.Collapsed;
        return matched && entry.OriginalVisibility == Visibility.Visible;
    }

    private static string Normalize(string value) =>
        value.Replace('ı', 'i').Replace('İ', 'I').Replace("’", "").Replace("'", "");

    private sealed record Entry(MenuItem Item, string Path, Visibility OriginalVisibility, Entry[] Children);
}
