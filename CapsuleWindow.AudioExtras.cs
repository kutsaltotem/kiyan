using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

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

    private void ShowMixerMenu(object sender, RoutedEventArgs e)
    {
        var menu = TrackMenu(new ContextMenu { PlacementTarget = MixerButton });
        var sessions = IsDemo ? [new AppVolume(1, "Spotify (demo)", .8f, false), new AppVolume(2, "Discord (demo)", .5f, false)] : AudioDevices.Sessions();
        if (sessions.Count == 0) menu.Items.Add(new MenuItem { Header = Loc.T("Şu an ses çalan uygulama yok"), IsEnabled = false });
        foreach (var session in sessions)
        {
            var row = new Grid { Width = 250 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });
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
            menu.Items.Add(new MenuItem { Header = row, StaysOpenOnClick = true });
        }
        menu.IsOpen = true;
    }
}
