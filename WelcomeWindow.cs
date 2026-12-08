using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;

namespace Kiyan;

/// <summary>İlk açılışta gösterilen “merhaba” karşılama ekranı.</summary>
internal sealed class WelcomeWindow : Window
{
    internal WelcomeWindow(Action start, Action hints)
    {
        Title = "Kiyan'a hoş geldin";
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = true;
        AppIdentity.Apply(this);
        Topmost = true;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.WidthAndHeight;
        WindowStartupLocation = WindowStartupLocation.Manual;
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");

        var hello = new TextBlock
        {
            Text = "merhaba", FontFamily = new FontFamily("Segoe Script"), FontSize = 60, HorizontalAlignment = HorizontalAlignment.Center,
            Foreground = new LinearGradientBrush(Color.FromRgb(0xFF, 0xFF, 0xFF), Color.FromRgb(0x6F, 0xDD, 0xC0), 0),
            Effect = new DropShadowEffect { Color = Color.FromRgb(0x6F, 0xDD, 0xC0), BlurRadius = 24, ShadowDepth = 0, Opacity = .45 }
        };
        var title = new TextBlock { Text = "Kiyan'a hoş geldin", FontSize = 17, FontWeight = FontWeights.Bold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 2, 0, 0) };
        var subtitle = new TextBlock { Text = "Bilgisayarınla etkileşimin yeni bir yolu", FontSize = 12.5, Foreground = new SolidColorBrush(Color.FromRgb(0xA3, 0xA5, 0xAD)), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 3, 0, 16) };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        buttons.Children.Add(Pill("▷  Kullanmaya Başla", Color.FromRgb(0x1F, 0x7F, 0xD6), () => { start(); Close(); }));
        buttons.Children.Add(Pill("İpuçlarını Gör", Color.FromRgb(0x1E, 0x24, 0x30), () => { hints(); Close(); }));
        var stack = new StackPanel { Margin = new Thickness(34, 18, 34, 24) };
        stack.Children.Add(hello);
        stack.Children.Add(title);
        stack.Children.Add(subtitle);
        stack.Children.Add(buttons);
        Content = new Border
        {
            Background = Brushes.Black, CornerRadius = new CornerRadius(26), BorderBrush = new SolidColorBrush(Color.FromRgb(0x24, 0x26, 0x2C)),
            BorderThickness = new Thickness(1), Child = stack, Margin = new Thickness(16),
            Effect = new DropShadowEffect { BlurRadius = 22, ShadowDepth = 0, Opacity = .6 }
        };
        Loc.Apply(this);
        MouseLeftButtonDown += (_, _) => { try { DragMove(); } catch (InvalidOperationException) { } };
        KeyDown += (_, e) => { if (e.Key == Key.Escape) { start(); Close(); } };
        Loaded += (_, _) =>
        {
            var work = SystemParameters.WorkArea;
            Left = work.Left + (work.Width - ActualWidth) / 2;
            Top = work.Top + 70;
            if (SystemParameters.ClientAreaAnimation)
            {
                Opacity = 0;
                BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(380)));
                hello.RenderTransform = new TranslateTransform(0, 10);
                hello.RenderTransform.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(10, 0, TimeSpan.FromMilliseconds(520))
                { EasingFunction = new BackEase { Amplitude = .4, EasingMode = EasingMode.EaseOut } });
            }
        };
    }

    private static Button Pill(string text, Color fill, Action click)
    {
        var template = new ControlTemplate(typeof(Button));
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.BackgroundProperty, new SolidColorBrush(fill));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(17));
        border.SetValue(Border.PaddingProperty, new Thickness(20, 8, 20, 9));
        border.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
        template.VisualTree = border;
        var button = new Button
        {
            Template = template, Margin = new Thickness(6, 0, 6, 0), Cursor = Cursors.Hand,
            Content = new TextBlock { Text = text, Foreground = Brushes.White, FontWeight = FontWeights.SemiBold, FontSize = 13 }
        };
        System.Windows.Automation.AutomationProperties.SetName(button, text.Trim('▷', ' '));
        button.Click += (_, _) => click();
        return button;
    }
}
