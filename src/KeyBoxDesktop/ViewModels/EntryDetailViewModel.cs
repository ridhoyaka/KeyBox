using System.Windows.Input;
using KeyBoxDesktop.Commands;
using KeyBoxDesktop.Models;
using KeyBoxDesktop.Services;

namespace KeyBoxDesktop.ViewModels;

public class EntryDetailViewModel : BaseViewModel
{
    private readonly VaultService _vault;
    private readonly ClipboardService _clipboard;
    private readonly LogService _log;

    // ─── Properties ──────────────────────────────────────────────────────────

    private KeyEntry? _entry;
    public KeyEntry? Entry
    {
        get => _entry;
        set { SetProperty(ref _entry, value); OnPropertyChanged(nameof(IsLoaded)); }
    }

    public bool IsLoaded => _entry is not null;

    private bool _secretRevealed;
    public bool SecretRevealed
    {
        get => _secretRevealed;
        set { SetProperty(ref _secretRevealed, value); OnPropertyChanged(nameof(SecretDisplay)); }
    }

    public string SecretDisplay =>
        _entry is null ? string.Empty
        : _secretRevealed ? _entry.Secret
        : new string('●', Math.Min(_entry.Secret.Length, 20));

    private string _clipboardCountdown = string.Empty;
    public string ClipboardCountdown
    {
        get => _clipboardCountdown;
        set => SetProperty(ref _clipboardCountdown, value);
    }

    private string _statusMessage = string.Empty;
    public string StatusMessage
    {
        get => _statusMessage;
        set => SetProperty(ref _statusMessage, value);
    }

    // ─── Commands ────────────────────────────────────────────────────────────

    public ICommand RevealCommand { get; }
    public ICommand CopySecretCommand { get; }
    public ICommand EditCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand BackCommand { get; }

    // ─── Callbacks ───────────────────────────────────────────────────────────

    public Action<KeyEntry>? OnEdit;
    public Action? OnDeleted;
    public Action? OnBack;
    public Func<string, bool>? ConfirmDelete;

    public EntryDetailViewModel(VaultService vault, ClipboardService clipboard, LogService log)
    {
        _vault = vault;
        _clipboard = clipboard;
        _log = log;

        RevealCommand = new RelayCommand(ToggleReveal, () => IsLoaded);
        CopySecretCommand = new RelayCommand(DoCopySecret, () => IsLoaded);
        EditCommand = new RelayCommand(DoEdit, () => IsLoaded);
        DeleteCommand = new RelayCommand(DoDelete, () => IsLoaded);
        BackCommand = new RelayCommand(() => OnBack?.Invoke());

        _clipboard.CountdownTick += secs =>
            ClipboardCountdown = secs > 0 ? $"Clipboard dibersihkan dalam {secs}s" : string.Empty;
        _clipboard.ClipboardCleared += () => ClipboardCountdown = string.Empty;
    }

    public void LoadEntry(KeyEntry entry)
    {
        Entry = entry;
        SecretRevealed = false;
        ClipboardCountdown = string.Empty;
    }

    private void ToggleReveal()
    {
        SecretRevealed = !SecretRevealed;
    }

    private void DoCopySecret()
    {
        if (_entry is null) return;

        var settings = _vault.GetSettings();
        _clipboard.CopyWithAutoClear(_entry.Secret, settings.ClipboardClearSeconds);
        StatusMessage = "Secret disalin ke clipboard.";
        _log.Info($"Secret disalin ke clipboard untuk entry '{_entry.Id}'");
    }

    private void DoEdit()
    {
        if (_entry is null) return;
        OnEdit?.Invoke(_entry);
    }

    private void DoDelete()
    {
        if (_entry is null) return;

        bool confirmed = ConfirmDelete?.Invoke($"Hapus '{_entry.Title}'?") ?? false;
        if (!confirmed) return;

        try
        {
            _vault.DeleteEntry(_entry.Id);
            _log.Info($"Entry dihapus: {_entry.Id}");
            OnDeleted?.Invoke();
        }
        catch (Exception ex)
        {
            _log.Error("Hapus entry gagal", ex);
            StatusMessage = $"Gagal menghapus: {ex.Message}";
        }
    }
}
