using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Kiyan;

internal enum ActivityTone { Accent, Warning, Danger }

/// <summary>Başı ve sonu olan canlı iş (iOS Live Activity benzeri): ağ, kayıt, indirme, servis durumu…</summary>
internal sealed record LiveActivity(string Id, string Icon, string Short, string Detail, int Priority = 0,
    ActivityTone Tone = ActivityTone.Accent, Action? Click = null);

/// <summary>
/// Etkinlik altyapısı. Medya veya zamanlayıcı varken en öncelikli etkinlik kompakt kapsülde ikinci bir küçük çip olarak
/// yanda durur (iOS minimal görünümü gibi iki etkinlik yan yana); başka bir şey yokken başlık satırını kullanır.
/// </summary>
public partial class CapsuleWindow
{
    private readonly Dictionary<string, LiveActivity> activities = new();

    internal IReadOnlyCollection<LiveActivity> Activities => activities.Values;
    private LiveActivity[] orderedActivities = [];
    internal LiveActivity? TopActivity => orderedActivities.Length == 0 ? null : orderedActivities[0];

    internal void SetActivity(LiveActivity activity)
    {
        if (activities.TryGetValue(activity.Id, out var existing) && existing == activity) return;
        activities[activity.Id] = activity;
        ActivitiesChanged();
    }

    private static string FirstLine(string text) => text.Split('\n', 2)[0];

    internal void ClearActivity(string id)
    {
        if (activities.Remove(id)) ActivitiesChanged();
    }

    /// <summary>UpdateHeaderText'ten çağrılır: çipi ve erişilebilir metni ayarlar.</summary>
    private bool chipClickHooked;

    /// <summary>Basılınca (kapsül düğmesi fareyi yakalamadan önce) en öncelikli etkinliğin eylemi (ör. raporu aç); eylemi yoksa tıklama paneli açar.</summary>
    private void ChipClicked(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (TopActivity?.Click is not { } click) return;
        e.Handled = true;
        click();
    }

    internal void FillActivityList(ItemsControl list)
    {
        foreach (var activity in orderedActivities)
        {
            var row = new MenuItem
            {
                Header = new TextBlock { Text = activity.Detail, TextWrapping = TextWrapping.Wrap, MaxWidth = 360 },
                StaysOpenOnClick = activity.Click is null
            };
            AutomationProperties.SetName(row, activity.Detail);
            if (activity.Click is not null)
                row.Click += (_, _) =>
                {
                    if (activities.TryGetValue(activity.Id, out var current) && current == activity)
                        current.Click?.Invoke();
                };
            list.Items.Add(row);
        }
    }

    private void AddActivityMenu(ContextMenu menu)
    {
        if (orderedActivities.Length == 0) return;
        var list = new MenuItem { Header = Loc.T("Canlı Etkinlikler") + $" ({orderedActivities.Length})",
            InputGestureText = "Ctrl+Shift+A" };
        FillActivityList(list);
        menu.Items.Add(list);
    }

    private void OpenActivityList()
    {
        var menu = TrackMenu(new ContextMenu { PlacementTarget = Panel,
            Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom });
        AutomationProperties.SetName(menu, Loc.T("Canlı Etkinlikler"));
        FillActivityList(menu);
        menu.IsOpen = true;
    }

    private void RenderActivityChip(bool horizontalCompact, bool headerBusy)
    {
        if (!chipClickHooked) { ActivityChip.PreviewMouseLeftButtonDown += ChipClicked; chipClickHooked = true; }
        ActivityChip.Visibility = TopActivity is not null && horizontalCompact && headerBusy
            ? Visibility.Visible : Visibility.Collapsed;
        RenderActivityStrip();
    }

    private void ActivitiesChanged()
    {
        orderedActivities = activities.Values.OrderByDescending(a => a.Priority).ThenBy(a => a.Id).ToArray();
        if (TopActivity is not { } top)
        {
            ActivityChip.ToolTip = null;
            ActivityChip.Cursor = null;
            AutomationProperties.SetName(ActivityChip, "");
            UpdateHeaderText();
            return;
        }
        ActivityIcon.Data = Glyphs.Parse(top.Icon);
        ActivityText.Text = top.Short + (activities.Count > 1 ? $" +{activities.Count - 1}" : "");
        string brush = top.Tone switch { ActivityTone.Danger => "Danger", ActivityTone.Warning => "Warning", _ => "Accent" };
        ActivityIcon.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, brush);
        ActivityText.SetResourceReference(System.Windows.Controls.TextBlock.ForegroundProperty, brush);
        ActivityChip.ToolTip = string.Join("\n", orderedActivities.Select(a => a.Detail));
        ActivityChip.Cursor = top.Click is null ? null : System.Windows.Input.Cursors.Hand;
        AutomationProperties.SetName(ActivityChip, ActivityChip.ToolTip as string ?? "");
        UpdateHeaderText();
    }
}
