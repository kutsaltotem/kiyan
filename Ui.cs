using System.Windows;
using System.Windows.Media;

namespace Kiyan;

/// <summary>Düğme şablonlarının okuduğu simge ve dolgu bilgileri.</summary>
public static class Ui
{
    public static readonly DependencyProperty IconProperty = DependencyProperty.RegisterAttached("Icon", typeof(Geometry),
        typeof(Ui), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty FilledProperty = DependencyProperty.RegisterAttached("Filled", typeof(bool),
        typeof(Ui), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty ImageProperty = DependencyProperty.RegisterAttached("Image", typeof(ImageSource),
        typeof(Ui), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static Geometry? GetIcon(DependencyObject element) => (Geometry?)element.GetValue(IconProperty);
    public static void SetIcon(DependencyObject element, Geometry? value) => element.SetValue(IconProperty, value);
    public static bool GetFilled(DependencyObject element) => (bool)element.GetValue(FilledProperty);
    public static void SetFilled(DependencyObject element, bool value) => element.SetValue(FilledProperty, value);
    public static ImageSource? GetImage(DependencyObject element) => (ImageSource?)element.GetValue(ImageProperty);
    public static void SetImage(DependencyObject element, ImageSource? value) => element.SetValue(ImageProperty, value);
}
