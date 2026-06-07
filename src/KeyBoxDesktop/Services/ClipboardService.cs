using System.Windows;
using System.Windows.Threading;

namespace KeyBoxDesktop.Services;

/// <summary>
/// Copies secrets to clipboard and auto-clears after a configurable timeout.
/// Only clears the clipboard if the content hasn't been changed by the user.
/// </summary>
public class ClipboardService
{
    private DispatcherTimer? _clearTimer;
    private string? _copiedSecret;

    public event Action<int>? CountdownTick;   // seconds remaining
    public event Action? ClipboardCleared;

    // ─── Copy ────────────────────────────────────────────────────────────────

    /// <summary>
    /// Copies <paramref name="secret"/> to clipboard and starts the auto-clear timer.
    /// </summary>
    public void CopyWithAutoClear(string secret, int clearAfterSeconds)
    {
        if (string.IsNullOrEmpty(secret)) return;

        Application.Current.Dispatcher.Invoke(() =>
        {
            Clipboard.SetText(secret);
        });

        _copiedSecret = secret;
        StartClearTimer(clearAfterSeconds);
    }

    // ─── Clear ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Immediately clears the clipboard if it still contains the copied secret.
    /// </summary>
    public void ClearNow()
    {
        StopTimer();
        ClearIfMatches();
    }

    // ─── Private ─────────────────────────────────────────────────────────────

    private int _secondsRemaining;

    private void StartClearTimer(int seconds)
    {
        StopTimer();
        _secondsRemaining = seconds;

        _clearTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _clearTimer.Tick += OnTimerTick;
        _clearTimer.Start();
    }

    private void OnTimerTick(object? sender, EventArgs e)
    {
        _secondsRemaining--;
        CountdownTick?.Invoke(_secondsRemaining);

        if (_secondsRemaining <= 0)
        {
            StopTimer();
            ClearIfMatches();
            ClipboardCleared?.Invoke();
        }
    }

    private void ClearIfMatches()
    {
        if (_copiedSecret is null) return;

        Application.Current.Dispatcher.Invoke(() =>
        {
            try
            {
                if (Clipboard.ContainsText())
                {
                    string current = Clipboard.GetText();
                    if (current == _copiedSecret)
                    {
                        Clipboard.Clear();
                    }
                }
            }
            catch
            {
                // Clipboard access can fail transiently — ignore silently
            }
            finally
            {
                _copiedSecret = null;
            }
        });
    }

    private void StopTimer()
    {
        if (_clearTimer is not null)
        {
            _clearTimer.Stop();
            _clearTimer.Tick -= OnTimerTick;
            _clearTimer = null;
        }
    }
}
