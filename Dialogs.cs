using System.Linq;
using System.Windows;

namespace Kiyan;

/// <summary>
/// Dosya/klasör seçme ve onay pencerelerini her zaman önde açar. Kiyan'ın kapsülü hep en üstte durduğundan sahipsiz bir
/// pencere onun arkasında kalabiliyor; Kiyan da modal pencere açıkken tıklanmadığı için donmuş gibi görünüyordu.
/// Pencere, o an etkin Kiyan penceresine (ayarlar) ya da kapsüle bağlanır; sahipli pencere sahibinin önünde durur.
/// </summary>
internal static class Dialogs
{
    internal static Window? Owner()
    {
        var app = Application.Current;
        if (app is null) return null;
        return app.Windows.OfType<Window>().FirstOrDefault(window => window.IsActive && window.IsVisible)
            ?? (app.MainWindow is { IsVisible: true } main ? main : null);
    }

    internal static bool Show(Microsoft.Win32.CommonDialog dialog) =>
        (Owner() is { } owner ? dialog.ShowDialog(owner) : dialog.ShowDialog()) == true;

    internal static MessageBoxResult Message(string text, string caption = "Kiyan", MessageBoxButton buttons = MessageBoxButton.OK,
        MessageBoxImage image = MessageBoxImage.None, MessageBoxResult defaultResult = MessageBoxResult.None) =>
        Owner() is { } owner
            ? MessageBox.Show(owner, text, caption, buttons, image, defaultResult)
            // Sahip yoksa (kurulum/kaldırma sırasında) pencere en üstte açılsın.
            : MessageBox.Show(text, caption, buttons, image, defaultResult, MessageBoxOptions.DefaultDesktopOnly);
}
