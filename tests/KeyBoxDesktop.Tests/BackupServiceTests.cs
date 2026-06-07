using KeyBoxDesktop.Services;
using Xunit;

namespace KeyBoxDesktop.Tests;

public class BackupServiceTests : IDisposable
{
    private readonly CryptoService _crypto = new();
    private readonly VaultService _vault;
    private readonly BackupService _backup;
    private readonly string _tempDir;

    public BackupServiceTests()
    {
        _vault = new VaultService(_crypto);
        _backup = new BackupService(_vault);
        _tempDir = Path.Combine(Path.GetTempPath(), "KeyBoxBackupTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }

    private (string vaultPath, byte[] usbSecret, string pin) SetupAndUnlock()
    {
        string vaultPath = Path.Combine(_tempDir, "vault.kbx");
        byte[] usbSecret = _crypto.GenerateRandomBytes(32);
        string pin = "BackupPin!";
        _vault.CreateVault(vaultPath, usbSecret, pin);
        _vault.Unlock(vaultPath, usbSecret, pin);
        return (vaultPath, usbSecret, pin);
    }

    [Fact]
    public void CreateBackup_ProducesFile()
    {
        SetupAndUnlock();
        string backupFolder = Path.Combine(_tempDir, "backups");

        string backupPath = _backup.CreateBackup(backupFolder);

        Assert.True(File.Exists(backupPath));
        Assert.EndsWith(".kbx.bak", backupPath);
    }

    [Fact]
    public void CreateBackup_FileDoesNotContainPlaintext()
    {
        SetupAndUnlock();
        // Add an entry with a recognisable secret
        _vault.AddEntry(new Models.KeyEntry
        {
            Title = "TestEntry",
            Category = "API Key",
            SecretType = "API Key",
            Secret = "super_plaintext_secret_xyz"
        });

        string backupFolder = Path.Combine(_tempDir, "backups");
        string backupPath = _backup.CreateBackup(backupFolder);

        string content = File.ReadAllText(backupPath);
        Assert.DoesNotContain("super_plaintext_secret_xyz", content);
        Assert.DoesNotContain("TestEntry", content);
    }

    [Fact]
    public void ValidateBackup_ValidFile_ReturnsMetadata()
    {
        var (vaultPath, _, _) = SetupAndUnlock();
        string backupFolder = Path.Combine(_tempDir, "backups");
        string backupPath = _backup.CreateBackup(backupFolder);

        var meta = _backup.ValidateBackup(backupPath);
        Assert.Equal(1, meta.Version);
        Assert.False(string.IsNullOrWhiteSpace(meta.VaultId));
    }

    [Fact]
    public void ValidateBackup_NonExistentFile_ThrowsFileNotFoundException()
    {
        Assert.Throws<FileNotFoundException>(() =>
            _backup.ValidateBackup(Path.Combine(_tempDir, "missing.kbx.bak")));
    }

    [Fact]
    public void RestoreBackup_ThenUnlock_Succeeds()
    {
        var (_, usbSecret, pin) = SetupAndUnlock();
        _vault.AddEntry(new Models.KeyEntry
        {
            Title = "Restore Test",
            Category = "Token",
            SecretType = "Token",
            Secret = "restore_secret_abc"
        });

        string backupFolder = Path.Combine(_tempDir, "backups");
        string backupPath = _backup.CreateBackup(backupFolder);
        _vault.Lock();

        // Restore to a new path
        string restoredPath = Path.Combine(_tempDir, "restored.kbx");
        _backup.RestoreBackup(backupPath, restoredPath);

        // Should be unlockable with same credentials
        var vault2 = new VaultService(_crypto);
        vault2.Unlock(restoredPath, usbSecret, pin);
        Assert.True(vault2.IsUnlocked);
        Assert.Single(vault2.GetEntries());
        Assert.Equal("restore_secret_abc", vault2.GetEntries()[0].Secret);
    }
}
