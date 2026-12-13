using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Threading;
using Point = System.Drawing.Point;

namespace Kiyan;

/// <summary>YASB üst şeridinden açılan panel: imleç şeritte ya da paneldeyken açık kalır, ayrılınca kapanır.</summary>
public partial class CapsuleWindow
{
    private BarBridge? barBridge;
    private bool barOpened;
    /// <summary>Şeritten açılan panelin geçici ekranı; panel kapanınca kapsül ayarlardaki ekrana döner.</summary>
    private string? barDisplay;

    private void InitializeBarBridge()
    {
        Loaded += (_, _) =>
        {
            if (IsDemo || barBridge is not null) return;
            try
            {
                barBridge = new BarBridge(BarBridge.DefaultFolder, async request =>
                    await Dispatcher.InvokeAsync(() => BarBridge.FreshId(request, BarBridge.Now) is not null && OpenFromBar(BarBridge.Origin(request)),
                        DispatcherPriority.Input));
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
            {
                AppLog.Error("YASB köprüsü açılamadı", error);
            }
        };
        Closing += (_, _) => { barBridge?.Dispose(); barBridge = null; };
    }

    /// <summary>Paneli şeridin bulunduğu ekranda açar; açamıyorsa (F10 ile gizli, o ekranda tam ekran uygulama) false döner.</summary>
    internal bool OpenFromBar(Point? origin = null)
    {
        if (closing || handle == IntPtr.Zero || hiddenByGesture || preferences.Edge != DockEdge.Top) return false;
        var screen = origin is { } point ? System.Windows.Forms.Screen.FromPoint(point)
            : System.Windows.Forms.Screen.PrimaryScreen ?? Display();
        if (preferences.HideFullscreen && fullscreen(screen)) return false;
        if (Display().DeviceName != screen.DeviceName)
        {
            barDisplay = screen.DeviceName;
            // Kapsül ana ekrandaki oyun yüzünden gizliyse önce taşınır, sonra gösterilir: oyunun üstünde bir an bile belirmez.
            if (!IsVisible)
                Native.Place(handle, AvailableWorkArea(screen), Width, Height, preferences.Edge, CurrentLayout().Inset * UiScale,
                    HorizontalOffset, test, raise: false);
            PlaceAndCheck();
        }
        if (!IsVisible) { barDisplay = null; return false; }
        if (!expanded)
        {
            edgeHover.Reset(waitForExit: true);
            Expand(true);
        }
        autoPopup = false;
        popupTimer.Stop();
        barOpened = true;
        // İmleç zaten şeritte; hemen geri çekilse de panel açık takılı kalmasın.
        seenInside = true;
        leftPanelAt = null;
        UpdatePointerTimer();
        return true;
    }

    /// <summary>Kapanma animasyonu bitince kapsülü ayarlardaki ekrana döndürür.</summary>
    private void ReturnFromBar()
    {
        if (expanded || barDisplay is null) return;
        barDisplay = null;
        if (!closing) PlaceAndCheck();
    }

    internal string? BarDisplay => barDisplay;

    /// <summary>
    /// İmleç panelin üstünde kalan şeritte mi. Genişlik açılmış panelinkidir: açılış animasyonunda pencere henüz dardır.
    /// </summary>
    internal static bool InBarStrip(Point point, System.Windows.Rect window, int screenTop, double expandedWidth) =>
        point.Y >= screenTop && point.Y < window.Top
        && Math.Abs(point.X - (window.Left + window.Width / 2)) <= expandedWidth / 2;

    private bool OverBarStrip(Point point) => barOpened && Native.WindowBounds(handle, out var bounds)
        && InBarStrip(point, bounds, Display().Bounds.Top, ExpectedExpandedWidth * UiScale * Native.DpiScale(handle));
}
