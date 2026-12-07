using System.Windows;
using System.Windows.Media;

namespace Kiyan;

public sealed class DotClock : FrameworkElement
{
    private static readonly string[] Digits =
    [
        "111101101101111", "010110010010111", "111001111100111", "111001111001111", "101101111001001",
        "111100111001111", "111100111101111", "111001001001001", "111101111101111", "111101111001111"
    ];

    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(nameof(Text), typeof(string),
        typeof(DotClock), new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty DotBrushProperty = DependencyProperty.Register(nameof(DotBrush), typeof(Brush),
        typeof(DotClock), new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));

    public string Text { get => (string)GetValue(TextProperty); set => SetValue(TextProperty, value); }
    public Brush DotBrush { get => (Brush)GetValue(DotBrushProperty); set => SetValue(DotBrushProperty, value); }

    protected override void OnRender(DrawingContext drawing)
    {
        const double pitch = 4, radius = 1.35;
        double x = 2;
        foreach (char symbol in Text)
        {
            if (symbol == ':')
            {
                drawing.DrawEllipse(DotBrush, null, new Point(x, 2 + pitch), radius, radius);
                drawing.DrawEllipse(DotBrush, null, new Point(x, 2 + pitch * 3), radius, radius);
                x += pitch * 2;
            }
            else if (symbol is >= '0' and <= '9')
            {
                string dots = Digits[symbol - '0'];
                for (int i = 0; i < dots.Length; i++)
                    if (dots[i] == '1')
                        drawing.DrawEllipse(DotBrush, null, new Point(x + i % 3 * pitch, 2 + i / 3 * pitch), radius, radius);
                x += pitch * 4;
            }
        }
    }
}
