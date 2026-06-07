using System.Collections.ObjectModel;
using System.Windows.Input;
using KeyBoxDesktop.Commands;
using KeyBoxDesktop.Models;
using KeyBoxDesktop.Services;

namespace KeyBoxDesktop.ViewModels;

public class SettingsViewModel : BaseViewModel
{
    private readonly VaultService _vault;
    private readonly UsbKeyService _usbService;
    private readonly BackupService _backup;
    private readonly LogService _log;

    // ─── Properties ──────────────────────────────────────────────────────────

    private int _autoLockMinutes = 5;
    public int AutoLockMinutes
    {
        get => _autoLockMinutes;
        set => SetProperty(ref _autoLockMinutes, value);
    }

    private int _clipboardClearSeconds = 30;
    public int ClipboardClearSeconds
    {
        get => _clipboardClearSeconds;
        set => SetProperty(ref _clipboardClearSeconds, value);
    }

    private bool _maskSecretsByDefault = true;
    public bool MaskSecretsByDefault
    {
        get => _maskSecretsByDefault;
        set => SetProperty(ref _maskSecretsByDefault, value);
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

    public ObservableCollection<string> AvailableUsbDrives { get; } = new();

    private string _selectedDrive = string.Empty;
    public string SelectedDrive
    {
        get => _selectedDrive;
        set => SetProperty(ref _selectedDrive, value);
    }

    // ─── Commands ────────────────────────────────────────────────────────────

    public ICommand SaveSettingsCommand { get; }
    public ICommand ChangePinCommand { get; }
    public ICommand RegisterNewUsbCommand { get; }
    public ICommand RefreshDrivesCommand { get; }
    public ICommand BackupVaultCommand { get; }
    public ICommand RestoreVaultCommand { get; }
    public ICommand CopyUsbKeyCommand { get; }
    public ICommand BackCommand { get; }

    // ─── Callbacks ───────────────────────────────────────────────────────────

    public Action? OnBack;
    public Action? OnBackupRequest;
    public Action? OnRestoreRequest;
    public Func<string>? GetNewPin;
    public Func<string>? GetConfirmPin;
    public Func<string>? GetUsbSecretForPinChange;
    public Action<string>? ShowMessage;
    public Func<string, bool>? ConfirmAction;

    public SettingsViewModel(
        VaultService vault,
        UsbKeyService usbService,
        BackupService backup,
        LogService log)
    {
        _vault = vault;
        _usbService = usbService;
        _backup = backup;
        _log = log;

        SaveSettingsCommand = new RelayCommand(DoSaveSettings);
        ChangePinCommand = new RelayCommand(DoChangePin);
        RegisterNewUsbCommand = new RelayCommand(DoRegisterNewUsb);
        RefreshDrivesCommand = new RelayCommand(DoRefreshDrives);
        BackupVaultCommand = new RelayCommand(() => OnBackupRequest?.Invoke());
        RestoreVaultCommand = new RelayCommand(() => OnRestoreRequest?.Invoke());
        CopyUsbKeyCommand = new RelayCommand(DoCopyUsbKey);
        BackCommand = new RelayCommand(() => OnBack?.Invoke());
    }

    public void Load()
    {
        if (!_vault.IsUnlocked) return;
        var settings = _vault.GetSettings();
        AutoLockMinutes = settings.AutoLockMinutes;
        ClipboardClearSeconds = settings.ClipboardClearSeconds;
        MaskSecretsByDefault = settings.MaskSecretsByDefault;
        DoRefreshDrives();
    }

    private void DoSaveSettings()
    {
        try
        {
            if (AutoLockMinutes < 1 || AutoLockMinutes > 120)
            { SetError("Auto-lock harus antara 1-120 menit."); return; }
            if (ClipboardClearSeconds < 5 || ClipboardClearSeconds > 300)
            { SetError("Clipboard clear harus antara 5-300 detik."); return; }

            _vault.UpdateSettings(new VaultSettings
            {
                AutoLockMinutes = AutoLockMinutes,
                ClipboardClearSeconds = ClipboardClearSeconds,
                MaskSecretsByDefault = MaskSecretsByDefault
            });
            SetSuccess("Pengaturan berhasil disimpan.");
        }
        catch (Exception ex)
        {
            _log.Error("Simpan settings gagal", ex);
            SetError($"Gagal menyimpan: {ex.Message}");
        }
    }

    private void DoChangePin()
    {
        string newPin = GetNewPin?.Invoke() ?? string.Empty;
        string confirmPin = GetConfirmPin?.Invoke() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(newPin)) { SetError("PIN baru tidak boleh kosong."); return; }
        if (newPin.Length < 6) { SetError("PIN minimal 6 karakter."); return; }
        if (newPin != confirmPin) { SetError("Konfirmasi PIN tidak sama."); return; }

        // We need the USB secret to re-wrap the DEK
        // We'll read it from the detected USB key
        try
        {
            var meta = _vault.LoadVaultMetadata(_vault.CurrentVaultPath!);
            var usbKey = _usbService.FindUsbKey(meta.VaultId);
            if (usbKey is null) { SetError("USB key tidak ditemukan. Pasang USB key untuk mengubah PIN."); return; }

            byte[] usbSecret = Convert.FromBase64String(usbKey.DeviceSecretB64);
            _vault.ChangePinAndSave(newPin, usbSecret);
            CryptoService.ZeroMemory(usbSecret);
            _log.Info("PIN berhasil diubah.");
            SetSuccess("PIN berhasil diubah.");
        }
        catch (Exception ex)
        {
            _log.Error("Ubah PIN gagal", ex);
            SetError($"Gagal mengubah PIN: {ex.Message}");
        }
    }

    private void DoRegisterNewUsb()
    {
        if (string.IsNullOrWhiteSpace(SelectedDrive)) { SetError("Pilih drive USB terlebih dahulu."); return; }

        bool confirmed = ConfirmAction?.Invoke(
            "Mendaftarkan USB key baru akan mengganti USB key lama pada drive ini. Lanjutkan?") ?? false;
        if (!confirmed) return;

        try
        {
            var meta = _vault.LoadVaultMetadata(_vault.CurrentVaultPath!);
            // We re-generate a new USB secret and re-wrap the DEK
            // For this, the user must also provide their current PIN
            // Simplified: we read the current USB key to get the device secret,
            // then create the file on the new drive with same secret
            var currentKey = _usbService.FindUsbKey(meta.VaultId);
            if (currentKey is null) { SetError("USB key asli tidak ditemukan. Tidak dapat mendaftarkan USB baru."); return; }

            _usbService.CopyUsbKey(currentKey, SelectedDrive);
            _log.Info("USB key baru didaftarkan.");
            SetSuccess("USB key baru berhasil didaftarkan.");
        }
        catch (Exception ex)
        {
            _log.Error("Registrasi USB baru gagal", ex);
            SetError($"Gagal mendaftarkan USB: {ex.Message}");
        }
    }

    private void DoCopyUsbKey()
    {
        if (string.IsNullOrWhiteSpace(SelectedDrive)) { SetError("Pilih drive USB target."); return; }

        bool confirmed = ConfirmAction?.Invoke(
            "Siapa pun yang memiliki salinan USB key dan PIN dapat membuka vault ini. Lanjutkan?") ?? false;
        if (!confirmed) return;

        try
        {
            var meta = _vault.LoadVaultMetadata(_vault.CurrentVaultPath!);
            var currentKey = _usbService.FindUsbKey(meta.VaultId);
            if (currentKey is null) { SetError("USB key tidak ditemukan."); return; }

            _usbService.CopyUsbKey(currentKey, SelectedDrive);
            SetSuccess("Salinan USB key berhasil dibuat.");
        }
        catch (Exception ex)
        {
            _log.Error("Salin USB key gagal", ex);
            SetError($"Gagal menyalin USB key: {ex.Message}");
        }
    }

    private void DoRefreshDrives()
    {
        AvailableUsbDrives.Clear();
        foreach (var d in _usbService.GetRemovableDrives())
            AvailableUsbDrives.Add(d);
        if (AvailableUsbDrives.Count > 0)
            SelectedDrive = AvailableUsbDrives[0];
    }

    private void SetError(string msg) { StatusMessage = msg; IsError = true; }
    private void SetSuccess(string msg) { StatusMessage = msg; IsError = false; }
}
