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

    private void InitializeBarBridge()
    {
        Loaded += (_, _) =>
        {
            if (IsDemo || barBridge is not null) return;
            try
            {
                barBridge = new BarBridge(BarBridge.DefaultFolder, async request =>
                    await Dispatcher.InvokeAsync(() => BarBridge.FreshId(request, BarBridge.Now) is not null && OpenFromBar(),
                        DispatcherPriority.Input));
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
            {
                AppLog.Error("YASB köprüsü açılamadı", error);
            }
        };
        Closing += (_, _) => { barBridge?.Dispose(); barBridge = null; };
    }

    /// <summary>Paneli şerit için açar; açamıyorsa (F10 ile gizli, tam ekran, başka ekran) false döner ve YASB kendi dashboard'unu gösterir.</summary>
    internal bool OpenFromBar()
    {
        if (closing || handle == IntPtr.Zero || hiddenByGesture || !IsVisible || preferences.Edge != DockEdge.Top) return false;
        var screen = Display();
        if (!screen.Primary || preferences.HideFullscreen && fullscreen(screen)) return false;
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

    /// <summary>
    /// İmleç panelin üstünde kalan şeritte mi. Genişlik açılmış panelinkidir: açılış animasyonunda pencere henüz dardır.
    /// </summary>
    internal static bool InBarStrip(Point point, System.Windows.Rect window, int screenTop, double expandedWidth) =>
        point.Y >= screenTop && point.Y < window.Top
        && Math.Abs(point.X - (window.Left + window.Width / 2)) <= expandedWidth / 2;

    private bool OverBarStrip(Point point) => barOpened && Native.WindowBounds(handle, out var bounds)
        && InBarStrip(point, bounds, Display().Bounds.Top, ExpectedExpandedWidth * UiScale * Native.DpiScale(handle));
}
