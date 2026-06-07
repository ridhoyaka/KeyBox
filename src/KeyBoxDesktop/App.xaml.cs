using System.Windows;
using KeyBoxDesktop.Services;

namespace KeyBoxDesktop;

public partial class App : Application
{
    // Single instances shared across the app
    public static CryptoService  Crypto     { get; } = new();
    public static VaultService   Vault      { get; } = new(Crypto);
    public static UsbKeyService  UsbKey     { get; } = new();
    public static ClipboardService Clipboard2 { get; } = new();
    public static AutoLockService AutoLock  { get; } = new();
    public static BackupService  Backup     { get; } = new(Vault);
    public static LogService     Log        { get; } = new();
    public static NavigationService Navigation { get; } = new();

    protected override void OnStartup(StartupEventArgs e)
    {
        // Tangkap semua unhandled exception dan tulis ke file sebelum crash
        AppDomain.CurrentDomain.UnhandledException += (s, ex) =>
            WriteCrashLog("AppDomain.UnhandledException", ex.ExceptionObject as Exception);

        DispatcherUnhandledException += (s, ex) =>
        {
            WriteCrashLog("Dispatcher.UnhandledException", ex.Exception);
            ex.Handled = true; // cegah crash agar pesan error sempat terbaca
            MessageBox.Show(
                $"Terjadi error yang tidak terduga:\n\n{ex.Exception.Message}\n\nDetail disimpan di:\n{CrashLogPath}",
                "KeyBox — Error", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        };

        base.OnStartup(e);
        Log.Info("KeyBox Desktop dimulai.");
    }

    protected override void OnExit(ExitEventArgs e)
    {
        AutoLock.Stop();
        Vault.Lock();
        Log.Info("KeyBox Desktop ditutup.");
        base.OnExit(e);
    }

    // ─── Crash Log ───────────────────────────────────────────────────────────

    private static string CrashLogPath =>
        System.IO.Path.Combine(
            AppContext.BaseDirectory,
            "keybox_crash.log");

    private static void WriteCrashLog(string source, Exception? ex)
    {
        try
        {
            var lines = new System.Text.StringBuilder();
            lines.AppendLine($"=== KeyBox Crash Report {DateTime.Now:yyyy-MM-dd HH:mm:ss} ===");
            lines.AppendLine($"Source: {source}");
            lines.AppendLine($"OS: {Environment.OSVersion}");
            lines.AppendLine($"BaseDirectory: {AppContext.BaseDirectory}");
            lines.AppendLine();
            AppendException(lines, ex);
            System.IO.File.AppendAllText(CrashLogPath, lines.ToString());
        }
        catch { /* jangan crash di dalam crash handler */ }
    }

    private static void AppendException(System.Text.StringBuilder sb, Exception? ex, int depth = 0)
    {
        if (ex is null) { sb.AppendLine("(null exception)"); return; }
        string indent = new string(' ', depth * 2);
        sb.AppendLine($"{indent}Type   : {ex.GetType().FullName}");
        sb.AppendLine($"{indent}Message: {ex.Message}");
        sb.AppendLine($"{indent}Stack  :");
        foreach (var line in (ex.StackTrace ?? "").Split('\n'))
            sb.AppendLine($"{indent}  {line.TrimEnd()}");
        if (ex.InnerException is not null)
        {
            sb.AppendLine($"{indent}--- InnerException ---");
            AppendException(sb, ex.InnerException, depth + 1);
        }
    }
}
