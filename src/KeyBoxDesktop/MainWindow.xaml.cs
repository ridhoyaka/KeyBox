using System.IO;
using System.Windows;
using System.Windows.Input;
using KeyBoxDesktop.Models;
using KeyBoxDesktop.Services;
using KeyBoxDesktop.ViewModels;
using KeyBoxDesktop.Views;
using Microsoft.Win32;

namespace KeyBoxDesktop;

public partial class MainWindow : Window
{
    private readonly SetupViewModel    _setupVm;
    private readonly UnlockViewModel   _unlockVm;
    private readonly DashboardViewModel _dashVm;
    private readonly EntryDetailViewModel _detailVm;
    private readonly EntryEditorViewModel _editorVm;
    private readonly SettingsViewModel  _settingsVm;

    public MainWindow()
    {
        InitializeComponent();

        // Wire up navigation service
        App.Navigation.SetHost(MainContent);

        // Build ViewModels
        _setupVm   = new SetupViewModel(App.Crypto, App.Vault, App.UsbKey, App.Log);
        _unlockVm  = new UnlockViewModel(App.Vault, App.UsbKey, App.Log);
        _dashVm    = new DashboardViewModel(App.Vault, App.Log);
        _detailVm  = new EntryDetailViewModel(App.Vault, App.Clipboard2, App.Log);
        _editorVm  = new EntryEditorViewModel(App.Vault, App.Log);
        _settingsVm = new SettingsViewModel(App.Vault, App.UsbKey, App.Backup, App.Log);

        WireSetup();
        WireUnlock();
        WireDashboard();
        WireDetail();
        WireEditor();
        WireSettings();

        // Auto-lock
        App.AutoLock.LockTriggered += () => Dispatcher.Invoke(DoLock);

        // Navigate to start
        NavigateToStart();
    }

    // ─── Startup ─────────────────────────────────────────────────────────────

    private void NavigateToStart()
    {
        // Check for last known vault
        string lastVault = LoadLastVaultPath();
        if (!string.IsNullOrWhiteSpace(lastVault) && File.Exists(lastVault))
        {
            _unlockVm.SetVaultPath(lastVault);
            App.Navigation.NavigateTo(new UnlockView { DataContext = _unlockVm });
        }
        else
        {
            App.Navigation.NavigateTo(new UnlockView { DataContext = _unlockVm });
        }
    }

    // ─── Wire Setup ──────────────────────────────────────────────────────────

    private void WireSetup()
    {
        _setupVm.BrowseVaultPath = () =>
        {
            var dlg = new SaveFileDialog
            {
                Title = "Pilih Lokasi Vault",
                Filter = "KeyBox Vault (*.kbx)|*.kbx",
                DefaultExt = ".kbx",
                FileName = "MyVault"
            };
            return dlg.ShowDialog() == true ? dlg.FileName! : string.Empty;
        };

        _setupVm.GetPin = () =>
        {
            var view = (SetupView)MainContent.Content;
            return view.PinBox.Password;
        };
        _setupVm.GetConfirmPin = () =>
        {
            var view = (SetupView)MainContent.Content;
            return view.ConfirmPinBox.Password;
        };

        _setupVm.OnSetupComplete = () =>
        {
            SaveLastVaultPath(_setupVm.VaultPath.EndsWith(".kbx", StringComparison.OrdinalIgnoreCase)
                ? _setupVm.VaultPath : _setupVm.VaultPath + ".kbx");

            MessageBox.Show(
                "Setup berhasil!\n\nVault dan USB key berhasil dibuat.\n\n" +
                "⚠️ Simpan USB key dan backup vault dengan aman.\n" +
                "Jika vault, USB key, atau PIN hilang, data tidak dapat dipulihkan.",
                "Setup Selesai", MessageBoxButton.OK, MessageBoxImage.Information);

            _unlockVm.SetVaultPath(_setupVm.VaultPath.EndsWith(".kbx") ? _setupVm.VaultPath : _setupVm.VaultPath + ".kbx");
            App.Navigation.NavigateTo(new UnlockView { DataContext = _unlockVm });
        };
    }

    // ─── Wire Unlock ─────────────────────────────────────────────────────────

    private void WireUnlock()
    {
        _unlockVm.BrowseVaultPath = () =>
        {
            var dlg = new OpenFileDialog
            {
                Title = "Pilih File Vault",
                Filter = "KeyBox Vault (*.kbx)|*.kbx"
            };
            return dlg.ShowDialog() == true ? dlg.FileName! : string.Empty;
        };

        _unlockVm.GetPin = () =>
        {
            var view = (UnlockView)MainContent.Content;
            return view.PinBox.Password;
        };

        _unlockVm.OnGoSetup = () =>
            App.Navigation.NavigateTo(new SetupView { DataContext = _setupVm });

        _unlockVm.OnUnlockSuccess = () =>
        {
            SaveLastVaultPath(_unlockVm.VaultPath);
            var settings = App.Vault.GetSettings();
            App.AutoLock.Start(settings.AutoLockMinutes);
            _dashVm.Load();
            App.Navigation.NavigateTo(new DashboardView { DataContext = _dashVm });
        };
    }

    // ─── Wire Dashboard ──────────────────────────────────────────────────────

    private void WireDashboard()
    {
        _dashVm.OnAddEntry = () =>
        {
            _editorVm.InitNew();
            App.Navigation.NavigateTo(new EntryEditorView { DataContext = _editorVm });
        };

        _dashVm.OnSelectEntry = entry =>
        {
            _detailVm.LoadEntry(entry);
            App.Navigation.NavigateTo(new EntryDetailView { DataContext = _detailVm });
        };

        _dashVm.OnLock = DoLock;

        _dashVm.OnBackup = DoBackup;

        _dashVm.OnSettings = () =>
        {
            _settingsVm.Load();
            App.Navigation.NavigateTo(new SettingsView { DataContext = _settingsVm });
        };
    }

    // ─── Wire Detail ─────────────────────────────────────────────────────────

    private void WireDetail()
    {
        _detailVm.OnBack = () =>
        {
            _dashVm.Refresh();
            App.Navigation.NavigateTo(new DashboardView { DataContext = _dashVm });
        };

        _detailVm.OnEdit = entry =>
        {
            _editorVm.InitEdit(entry);
            App.Navigation.NavigateTo(new EntryEditorView { DataContext = _editorVm });
        };

        _detailVm.OnDeleted = () =>
        {
            _dashVm.Refresh();
            App.Navigation.NavigateTo(new DashboardView { DataContext = _dashVm });
        };

        _detailVm.ConfirmDelete = msg =>
            MessageBox.Show(msg, "Konfirmasi Hapus",
                MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes;
    }

    // ─── Wire Editor ─────────────────────────────────────────────────────────

    private void WireEditor()
    {
        _editorVm.OnSaved = () =>
        {
            _dashVm.Refresh();
            App.Navigation.NavigateTo(new DashboardView { DataContext = _dashVm });
        };

        _editorVm.OnCancel = () =>
            App.Navigation.NavigateTo(new DashboardView { DataContext = _dashVm });
    }

    // ─── Wire Settings ───────────────────────────────────────────────────────

    private void WireSettings()
    {
        _settingsVm.OnBack = () =>
        {
            _dashVm.Refresh();
            App.Navigation.NavigateTo(new DashboardView { DataContext = _dashVm });
        };

        _settingsVm.OnBackupRequest = DoBackup;

        _settingsVm.OnRestoreRequest = DoRestore;

        _settingsVm.GetNewPin = () =>
        {
            var view = (SettingsView)MainContent.Content;
            return view.NewPinBox.Password;
        };
        _settingsVm.GetConfirmPin = () =>
        {
            var view = (SettingsView)MainContent.Content;
            return view.ConfirmNewPinBox.Password;
        };

        _settingsVm.ConfirmAction = msg =>
            MessageBox.Show(msg, "Konfirmasi",
                MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

        _settingsVm.ShowMessage = msg =>
            MessageBox.Show(msg, "Info", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    // ─── Lock ────────────────────────────────────────────────────────────────

    private void DoLock()
    {
        App.AutoLock.Stop();
        App.Clipboard2.ClearNow();
        App.Vault.Lock();
        App.Log.Info("Vault dikunci.");

        // Clear sensitive data from ViewModels
        _dashVm.FilteredEntries.Clear();

        App.Navigation.NavigateTo(new UnlockView { DataContext = _unlockVm });
    }

    // ─── Backup ──────────────────────────────────────────────────────────────

    private void DoBackup()
    {
        // Use OpenFolderDialog available in .NET 8 WPF
        var dlg = new OpenFolderDialog
        {
            Title = "Pilih folder untuk menyimpan backup vault"
        };
        if (dlg.ShowDialog() != true) return;

        try
        {
            string backupPath = App.Backup.CreateBackup(dlg.FolderName);
            App.Log.Info($"Backup vault berhasil: {backupPath}");
            MessageBox.Show($"Backup berhasil disimpan:\n{backupPath}",
                "Backup Berhasil", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            App.Log.Error("Backup gagal", ex);
            MessageBox.Show($"Backup gagal: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    // ─── Restore ─────────────────────────────────────────────────────────────

    private void DoRestore()
    {
        var openDlg = new OpenFileDialog
        {
            Title = "Pilih File Backup",
            Filter = "KeyBox Backup (*.kbx.bak)|*.kbx.bak|Semua File (*.*)|*.*"
        };
        if (openDlg.ShowDialog() != true) return;

        try
        {
            App.Backup.ValidateBackup(openDlg.FileName);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"File backup tidak valid: {ex.Message}", "Error",
                MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        var saveDlg = new SaveFileDialog
        {
            Title = "Pilih Lokasi Restore",
            Filter = "KeyBox Vault (*.kbx)|*.kbx",
            DefaultExt = ".kbx"
        };
        if (saveDlg.ShowDialog() != true) return;

        try
        {
            App.Backup.RestoreBackup(openDlg.FileName, saveDlg.FileName);
            App.Log.Info($"Vault berhasil dipulihkan ke: {saveDlg.FileName}");
            MessageBox.Show("Vault berhasil dipulihkan. Silakan buka vault yang dipulihkan.",
                "Restore Berhasil", MessageBoxButton.OK, MessageBoxImage.Information);

            // Navigate to unlock with restored vault
            DoLock();
            _unlockVm.SetVaultPath(saveDlg.FileName);
        }
        catch (Exception ex)
        {
            App.Log.Error("Restore gagal", ex);
            MessageBox.Show($"Restore gagal: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    // ─── Activity Tracking ───────────────────────────────────────────────────

    private void Window_MouseMove(object sender, MouseEventArgs e) =>
        App.AutoLock.RecordActivity();

    private void Window_KeyDown(object sender, KeyEventArgs e) =>
        App.AutoLock.RecordActivity();

    // ─── Settings Persistence ────────────────────────────────────────────────

    private static string SettingsPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "KeyBoxDesktop", "settings.json");

    private static string LoadLastVaultPath()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                var s = Utilities.JsonHelper.Deserialize<Models.AppSettings>(File.ReadAllText(SettingsPath));
                return s.LastVaultPath;
            }
        }
        catch { }
        return string.Empty;
    }

    private static void SaveLastVaultPath(string path)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
            File.WriteAllText(SettingsPath,
                Utilities.JsonHelper.Serialize(new Models.AppSettings { LastVaultPath = path }));
        }
        catch { }
    }
}
