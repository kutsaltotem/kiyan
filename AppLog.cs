using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace Kiyan;

/// <summary>
/// Yalnız yerel günlük: %LOCALAPPDATA%\Kiyan\logs\kiyan-YYYYMMDD.log, en fazla 5 dosya, dosya başına 512 KB.
/// Açılış, kapanış nedeni ve yakalanmamış hatalar yazılır; kişisel içerik (pano, parça adı) yazılmaz.
/// </summary>
internal static class AppLog
{
    private const int KeepFiles = 5;
    private const long MaxBytes = 512 * 1024;
    private static readonly object Gate = new();
    internal static string Folder { get; set; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Kiyan", "logs");
    internal static bool Enabled { get; set; } = true;

    internal static string CurrentFile => Path.Combine(Folder, $"kiyan-{DateTime.Now:yyyyMMdd}.log");

    internal static void Info(string message) => Write("BİLGİ", message);
    internal static void Error(string message, Exception? error = null) =>
        Write("HATA", error is null ? message : $"{message}: {error.GetType().Name}: {error.Message}{Environment.NewLine}{error.StackTrace}");

    internal static void Write(string level, string message)
    {
        if (!Enabled) return;
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(Folder);
                string file = CurrentFile;
                if (File.Exists(file) && new FileInfo(file).Length > MaxBytes) return;
                File.AppendAllText(file, $"{DateTime.Now:HH:mm:ss.fff} [{level}] {message}{Environment.NewLine}", Encoding.UTF8);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>Eski günlükleri temizler ve yakalanmamış hata kancalarını kurar.</summary>
    internal static void Start(Application app, string version)
    {
        Prune();
        Info($"Kiyan {version} açıldı · {Environment.OSVersion.Version} · {Environment.ProcessPath}");
        app.DispatcherUnhandledException += (_, e) =>
        {
            Error("Arayüz iş parçacığında yakalanmamış hata", e.Exception);
            // Tek bir bozuk olay tüm adayı kapatmasın; günlüğe yazıp devam et.
            e.Handled = e.Exception is not (OutOfMemoryException or StackOverflowException);
        };
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            Error($"Uygulama düzeyinde yakalanmamış hata (sonlanıyor: {e.IsTerminating})", e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, e) => { Error("Gözlenmeyen görev hatası", e.Exception); e.SetObserved(); };
        app.SessionEnding += (_, e) => Info($"Windows oturumu kapanıyor ({e.ReasonSessionEnding})");
        app.Exit += (_, e) => Info($"Kiyan kapandı (çıkış kodu {e.ApplicationExitCode})");
    }

    private static void Prune()
    {
        try
        {
            if (!Directory.Exists(Folder)) return;
            foreach (var old in new DirectoryInfo(Folder).GetFiles("kiyan-*.log").OrderByDescending(f => f.Name).Skip(KeepFiles))
                old.Delete();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
    }
}
