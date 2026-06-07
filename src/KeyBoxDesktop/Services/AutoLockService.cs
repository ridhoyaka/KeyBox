using System.Windows.Threading;

namespace KeyBoxDesktop.Services;

/// <summary>
/// Monitors user idle time and triggers vault lock after a configurable timeout.
/// </summary>
public class AutoLockService
{
    private readonly DispatcherTimer _timer;
    private DateTime _lastActivity = DateTime.UtcNow;
    private int _lockAfterMinutes = 5;
    private bool _enabled;

    public event Action? LockTriggered;

    public AutoLockService()
    {
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        _timer.Tick += CheckIdle;
    }

    // ─── Public API ──────────────────────────────────────────────────────────

    public void Start(int lockAfterMinutes)
    {
        _lockAfterMinutes = lockAfterMinutes;
        _lastActivity = DateTime.UtcNow;
        _enabled = true;
        _timer.Start();
    }

    public void Stop()
    {
        _enabled = false;
        _timer.Stop();
    }

    /// <summary>
    /// Call this on any user interaction (mouse move, key press) to reset the idle timer.
    /// </summary>
    public void RecordActivity()
    {
        _lastActivity = DateTime.UtcNow;
    }

    // ─── Private ─────────────────────────────────────────────────────────────

    private void CheckIdle(object? sender, EventArgs e)
    {
        if (!_enabled) return;

        var idle = DateTime.UtcNow - _lastActivity;
        if (idle.TotalMinutes >= _lockAfterMinutes)
        {
            Stop();
            LockTriggered?.Invoke();
        }
    }
}
