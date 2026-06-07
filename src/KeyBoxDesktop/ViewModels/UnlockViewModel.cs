using System.Collections.ObjectModel;
using System.Windows.Input;
using KeyBoxDesktop.Commands;
using KeyBoxDesktop.Models;
using KeyBoxDesktop.Services;

namespace KeyBoxDesktop.ViewModels;

public class UnlockViewModel : BaseViewModel
{
    private readonly VaultService _vault;
    private readonly UsbKeyService _usbService;
    private readonly LogService _log;

    private int _failedAttempts;
    private const int MaxAttempts = 5;
    private DateTime _lockoutUntil = DateTime.MinValue;

    // ─── Properties ──────────────────────────────────────────────────────────

    private string _vaultPath = string.Empty;
    public string VaultPath
    {
        get => _vaultPath;
        set { SetProperty(ref _vaultPath, value); TryAutoDetectUsb(); }
    }

    private string _usbStatus = "USB key belum terdeteksi.";
    public string UsbStatus
    {
        get => _usbStatus;
        set => SetProperty(ref _usbStatus, value);
    }

    private bool _usbFound;
    public bool UsbFound
    {
        get => _usbFound;
        set => SetProperty(ref _usbFound, value);
    }

    private string _statusMessage = string.Empty;
    public string StatusMessage
    {
        get => _statusMessage;
        set => SetProperty(ref _statusMessage, value);
    }

    private bool _isError;
    public bool IsError
    {
        get => _isError;
        set => SetProperty(ref _isError, value);
    }

    private bool _isBusy;
    public bool IsBusy
    {
        get => _isBusy;
        set { SetProperty(ref _isBusy, value); RelayCommand.RaiseCanExecuteChanged(); }
    }

    private UsbKeyFile? _detectedUsbKey;

    // ─── Commands ────────────────────────────────────────────────────────────

    public ICommand BrowseVaultCommand { get; }
    public ICommand DetectUsbCommand { get; }
    public ICommand UnlockCommand { get; }
    public ICommand GoSetupCommand { get; }

    // ─── Callbacks ───────────────────────────────────────────────────────────

    public Action? OnUnlockSuccess;
    public Action? OnGoSetup;
    public Func<string>? GetPin;
    public Func<string>? BrowseVaultPath;

    public UnlockViewModel(VaultService vault, UsbKeyService usbService, LogService log)
    {
        _vault = vault;
        _usbService = usbService;
        _log = log;

        BrowseVaultCommand = new RelayCommand(DoBrowseVault, () => !IsBusy);
        DetectUsbCommand = new RelayCommand(DoDetectUsb, () => !IsBusy);
        UnlockCommand = new RelayCommand(DoUnlock, CanUnlock);
        GoSetupCommand = new RelayCommand(() => OnGoSetup?.Invoke());
    }

    public void SetVaultPath(string path)
    {
        VaultPath = path;
    }

    private void DoBrowseVault()
    {
        var path = BrowseVaultPath?.Invoke();
        if (!string.IsNullOrWhiteSpace(path))
            VaultPath = path;
    }

    private void DoDetectUsb()
    {
        TryAutoDetectUsb();
    }

    private void TryAutoDetectUsb()
    {
        if (string.IsNullOrWhiteSpace(VaultPath)) return;

        try
        {
            var metadata = _vault.LoadVaultMetadata(VaultPath);
            var key = _usbService.FindUsbKey(metadata.VaultId);
            if (key is not null)
            {
                _detectedUsbKey = key;
                UsbStatus = "USB key terdeteksi.";
                UsbFound = true;
            }
            else
            {
                _detectedUsbKey = null;
                UsbStatus = "USB key tidak ditemukan.";
                UsbFound = false;
            }
        }
        catch
        {
            UsbStatus = "Gagal membaca vault.";
            UsbFound = false;
        }        RelayCommand.RaiseCanExecuteChanged();
    }

    private bool CanUnlock() => !IsBusy && !string.IsNullOrWhiteSpace(VaultPath) && UsbFound;

    private void DoUnlock()
    {
        StatusMessage = string.Empty;
        IsError = false;

        if (DateTime.UtcNow < _lockoutUntil)
        {
            int seconds = (int)(_lockoutUntil - DateTime.UtcNow).TotalSeconds;
            SetError($"Terlalu banyak percobaan gagal. Coba lagi dalam {seconds} detik.");
            return;
        }

        string pin = GetPin?.Invoke() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(pin))
        {
            SetError("Masukkan PIN terlebih dahulu.");
            return;
        }

        if (_detectedUsbKey is null)
        {
            SetError("USB key tidak ditemukan. Pastikan USB key terpasang.");
            return;
        }

        IsBusy = true;
        try
        {
            byte[] usbSecret = Convert.FromBase64String(_detectedUsbKey.DeviceSecretB64);
            _vault.Unlock(VaultPath, usbSecret, pin);
            CryptoService.ZeroMemory(usbSecret);

            _failedAttempts = 0;
            _log.Info($"Vault berhasil dibuka. VaultPath={VaultPath}");
            OnUnlockSuccess?.Invoke();
        }
        catch (Exception ex) when (ex is not null)
        {
            _failedAttempts++;
            _log.Error($"Unlock gagal (percobaan ke-{_failedAttempts})");

            if (_failedAttempts >= MaxAttempts)
            {
                _lockoutUntil = DateTime.UtcNow.AddSeconds(30);
                SetError("Terlalu banyak percobaan gagal. Tunggu 30 detik.");
            }
            else
            {
                int remaining = MaxAttempts - _failedAttempts;
                SetError($"Vault tidak dapat dibuka. PIN salah, USB salah, atau file telah berubah. ({remaining} percobaan tersisa)");
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void SetError(string msg)
    {
        StatusMessage = msg;
        IsError = true;
    }
}
