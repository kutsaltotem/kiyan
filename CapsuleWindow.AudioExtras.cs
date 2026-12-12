using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;

namespace Kiyan;

/// <summary>Ses panelinde çıkış seçici ve uygulama başına ses karıştırıcısı.</summary>
public partial class CapsuleWindow
{
    private void ShowOutputMenu(object sender, RoutedEventArgs e)
    {
        var menu = TrackMenu(new ContextMenu { PlacementTarget = OutputButton });
        var devices = IsDemo ? [new OutputDevice("a", "Hoparlör (demo)", true), new OutputDevice("b", "Kulaklık (demo)", false)] : AudioDevices.Outputs();
        if (devices.Count == 0) menu.Items.Add(new MenuItem { Header = Loc.T("Etkin ses çıkışı bulunamadı"), IsEnabled = false });
        foreach (var device in devices)
        {
            var item = new MenuItem { Header = device.Name, IsCheckable = true, IsChecked = device.IsDefault };
            var chosen = device;
            item.Click += (_, _) =>
            {
                if (IsDemo || AudioDevices.SetDefault(chosen.Id)) { AppLog.Info("Ses çıkışı değişti"); RefreshAudio(); }
                else TrackDetail.Text = Loc.T("Ses çıkışı değiştirilemedi");
            };
            menu.Items.Add(item);
        }
        menu.IsOpen = true;
    }

    internal static Button MixerMuteButton(AppVolume session, Func<uint, bool, bool> setMuted)
    {
        var button = new Button { Margin = new Thickness(8, 0, 0, 0), Padding = new Thickness(4, 2, 4, 2) };
        bool muted = session.Muted;
        void Refresh()
        {
            string action = Loc.T(muted ? "Sesi aç" : "Sessize al");
            button.Content = action;
            button.ToolTip = session.Name + " · " + action;
            AutomationProperties.SetName(button, (string)button.ToolTip);
            AutomationProperties.SetItemStatus(button, muted ? Loc.T("Sessiz") : "");
        }
        Refresh();
        button.Click += (_, _) =>
        {
            if (!setMuted(session.ProcessId, !muted))
            {
                button.ToolTip = Loc.T("Ses aygıtına ulaşılamadı");
                AutomationProperties.SetItemStatus(button, (string)button.ToolTip);
                return;
            }
            muted = !muted;
            Refresh();
        };
        return button;
    }

    private void ShowMixerMenu(object sender, RoutedEventArgs e)
    {
        var menu = TrackMenu(new ContextMenu { PlacementTarget = MixerButton });
        var sessions = IsDemo ? [new AppVolume(1, "Spotify (demo)", .8f, false), new AppVolume(2, "Discord (demo)", .5f, false)] : AudioDevices.Sessions();
        if (sessions.Count == 0) menu.Items.Add(new MenuItem { Header = Loc.T("Şu an ses çalan uygulama yok"), IsEnabled = false });
        foreach (var session in sessions)
        {
            var row = new Grid { Width = 344 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(94) });
            var label = new TextBlock { Text = session.Name, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, ToolTip = session.Name };
            var level = new TextBlock { Text = $"%{(int)Math.Round(session.Level * 100)}", VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };
            var slider = new Slider { Minimum = 0, Maximum = 100, Value = session.Level * 100, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 6, 0),
                IsMoveToPointEnabled = true };
            System.Windows.Automation.AutomationProperties.SetName(slider, session.Name + " " + Loc.T("ses düzeyi"));
            uint pid = session.ProcessId;
            slider.ValueChanged += (_, args) =>
            {
                level.Text = $"%{(int)Math.Round(args.NewValue)}";
                if (!IsDemo) AudioDevices.SetSessionVolume(pid, (float)(args.NewValue / 100));
            };
            Grid.SetColumn(slider, 1);
            Grid.SetColumn(level, 2);
            row.Children.Add(label);
            row.Children.Add(slider);
            row.Children.Add(level);
            var mute = MixerMuteButton(session, (id, muted) => IsDemo || AudioDevices.SetSessionMute(id, muted));
            Grid.SetColumn(mute, 3);
            row.Children.Add(mute);
            menu.Items.Add(new MenuItem { Header = row, StaysOpenOnClick = true });
        }
        menu.IsOpen = true;
    }
}
