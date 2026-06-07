using System.Collections.ObjectModel;
using System.Windows.Input;
using KeyBoxDesktop.Commands;
using KeyBoxDesktop.Services;

namespace KeyBoxDesktop.ViewModels;

public class SetupViewModel : BaseViewModel
{
    private readonly CryptoService _crypto;
    private readonly VaultService _vault;
    private readonly UsbKeyService _usbService;
    private readonly LogService _log;

    // ─── Properties ──────────────────────────────────────────────────────────

    private string _vaultPath = string.Empty;
    public string VaultPath
    {
        get => _vaultPath;
        set => SetProperty(ref _vaultPath, value);
    }

    private string _selectedDrive = string.Empty;
    public string SelectedDrive
    {
        get => _selectedDrive;
        set => SetProperty(ref _selectedDrive, value);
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

    public ObservableCollection<string> AvailableDrives { get; } = new();

    // ─── Commands ────────────────────────────────────────────────────────────

    public ICommand BrowseVaultPathCommand { get; }
    public ICommand RefreshDrivesCommand { get; }
    public ICommand SetupCommand { get; }

    // ─── Callbacks ───────────────────────────────────────────────────────────

    public Action? OnSetupComplete;
    public Func<string>? GetPin;
    public Func<string>? GetConfirmPin;
    public Func<string>? BrowseVaultPath;

    public SetupViewModel(
        CryptoService crypto,
        VaultService vault,
        UsbKeyService usbService,
        LogService log)
    {
        _crypto = crypto;
        _vault = vault;
        _usbService = usbService;
        _log = log;

        BrowseVaultPathCommand = new RelayCommand(DoBrowseVaultPath, () => !IsBusy);
        RefreshDrivesCommand = new RelayCommand(DoRefreshDrives, () => !IsBusy);
        SetupCommand = new RelayCommand(DoSetup, CanSetup);

        DoRefreshDrives();
    }

    private void DoBrowseVaultPath()
    {
        var path = BrowseVaultPath?.Invoke();
        if (!string.IsNullOrWhiteSpace(path))
            VaultPath = path;
    }

    private void DoRefreshDrives()
    {
        AvailableDrives.Clear();
        foreach (var drive in _usbService.GetRemovableDrives())
            AvailableDrives.Add(drive);

        if (AvailableDrives.Count > 0)
            SelectedDrive = AvailableDrives[0];
    }

    private bool CanSetup() => !IsBusy && !string.IsNullOrWhiteSpace(VaultPath)
                                        && !string.IsNullOrWhiteSpace(SelectedDrive);

    private void DoSetup()
    {
        StatusMessage = string.Empty;
        IsError = false;

        string pin = GetPin?.Invoke() ?? string.Empty;
        string confirmPin = GetConfirmPin?.Invoke() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(pin))
        {
            SetError("PIN tidak boleh kosong.");
            return;
        }
        if (pin.Length < 6)
        {
            SetError("PIN minimal 6 karakter.");
            return;
        }
        if (pin != confirmPin)
        {
            SetError("Konfirmasi PIN tidak sama.");
            return;
        }
        if (string.IsNullOrWhiteSpace(SelectedDrive))
        {
            SetError("Pilih USB drive terlebih dahulu.");
            return;
        }

        IsBusy = true;
        try
        {
            // Ensure vault path has .kbx extension
            string vaultPath = VaultPath.EndsWith(".kbx", StringComparison.OrdinalIgnoreCase)
                ? VaultPath : VaultPath + ".kbx";

            // Generate USB secret
            byte[] usbSecret = _crypto.GenerateRandomBytes(32);

            // Create vault
            var vaultFile = _vault.CreateVault(vaultPath, usbSecret, pin);

            // Write USB key
            _usbService.CreateUsbKey(SelectedDrive, vaultFile.VaultId, usbSecret);

            // Zero USB secret from memory
            CryptoService.ZeroMemory(usbSecret);

            _log.Info($"Setup vault berhasil. VaultId={vaultFile.VaultId}");
            StatusMessage = "Setup berhasil! Vault dan USB key berhasil dibuat.";
            IsError = false;

            OnSetupComplete?.Invoke();
        }
        catch (Exception ex)
        {
            _log.Error("Setup vault gagal", ex);
            SetError($"Setup gagal: {ex.Message}");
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
