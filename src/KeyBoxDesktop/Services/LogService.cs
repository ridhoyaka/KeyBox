using System.IO;

namespace KeyBoxDesktop.Services;

/// <summary>
/// Simple append-only file logger. Logs only non-sensitive events.
/// SECRET DATA, PIN, DEK, KEK, USB SECRET MUST NEVER BE PASSED HERE.
/// </summary>
public class LogService
{
    private readonly string _logPath;
    private readonly object _lock = new();

    public LogService()
    {
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string dir = Path.Combine(appData, "KeyBoxDesktop", "Logs");
        Directory.CreateDirectory(dir);
        _logPath = Path.Combine(dir, $"keybox_{DateTime.Now:yyyyMMdd}.log");
    }

    public void Info(string message) => Write("INFO", message);
    public void Warn(string message) => Write("WARN", message);
    public void Error(string message) => Write("ERROR", message);

    public void Error(string message, Exception ex) =>
        Write("ERROR", $"{message} | {ex.GetType().Name}: {ex.Message}");

    private void Write(string level, string message)
    {
        string line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [{level}] {message}";
        lock (_lock)
        {
            try
            {
                File.AppendAllText(_logPath, line + Environment.NewLine);
            }
            catch
            {
                // Log failures must never crash the app
            }
        }
    }
}
