using System.Security.Cryptography;
using KeyBoxDesktop.Models;
using KeyBoxDesktop.Services;
using Xunit;

namespace KeyBoxDesktop.Tests;

public class VaultServiceTests : IDisposable
{
    private readonly CryptoService _crypto = new();
    private readonly VaultService _vault;
    private readonly UsbKeyService _usbService = new();
    private readonly string _tempDir;

    public VaultServiceTests()
    {
        _vault = new VaultService(_crypto);
        _tempDir = Path.Combine(Path.GetTempPath(), "KeyBoxTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }

    private (string vaultPath, byte[] usbSecret, string pin) CreateTestVault()
    {
        string vaultPath = Path.Combine(_tempDir, "test.kbx");
        byte[] usbSecret = _crypto.GenerateRandomBytes(32);
        string pin = "TestPin123";
        _vault.CreateVault(vaultPath, usbSecret, pin);
        return (vaultPath, usbSecret, pin);
    }

    // ── Create Vault ─────────────────────────────────────────────────────

    [Fact]
    public void CreateVault_ProducesValidFile()
    {
        var (vaultPath, _, _) = CreateTestVault();
        Assert.True(File.Exists(vaultPath));

        var meta = _vault.LoadVaultMetadata(vaultPath);
        Assert.Equal(1, meta.Version);
        Assert.False(string.IsNullOrWhiteSpace(meta.VaultId));
        Assert.Equal("AES-256-GCM", meta.Crypto.Algorithm);
    }

    [Fact]
    public void CreateVault_FileDoesNotContainPlaintext()
    {
        var (vaultPath, _, pin) = CreateTestVault();
        string content = File.ReadAllText(vaultPath);

        // The PIN itself must not appear anywhere in the file
        Assert.DoesNotContain(pin, content);
        // "entries" (payload key) must not appear in plaintext
        Assert.DoesNotContain("\"entries\"", content);
    }

    // ── Unlock ───────────────────────────────────────────────────────────

    [Fact]
    public void Unlock_WithCorrectCredentials_Succeeds()
    {
        var (vaultPath, usbSecret, pin) = CreateTestVault();
        _vault.Unlock(vaultPath, usbSecret, pin);
        Assert.True(_vault.IsUnlocked);
    }

    [Fact]
    public void Unlock_WithWrongPin_ThrowsInvalidOperation()
    {
        var (vaultPath, usbSecret, _) = CreateTestVault();
        Assert.Throws<InvalidOperationException>(() =>
            _vault.Unlock(vaultPath, usbSecret, "WrongPin!"));
    }

    [Fact]
    public void Unlock_WithWrongUsbSecret_ThrowsInvalidOperation()
    {
        var (vaultPath, _, pin) = CreateTestVault();
        byte[] wrongUsb = _crypto.GenerateRandomBytes(32);
        Assert.Throws<InvalidOperationException>(() =>
            _vault.Unlock(vaultPath, wrongUsb, pin));
    }

    [Fact]
    public void Unlock_WithTamperedFile_ThrowsInvalidOperation()
    {
        var (vaultPath, usbSecret, pin) = CreateTestVault();

        // Tamper with the ciphertext
        string json = File.ReadAllText(vaultPath);
        // Corrupt the vaultCiphertextB64 value slightly
        var vf = Utilities.JsonHelper.Deserialize<Models.VaultFile>(json);
        var ct = Convert.FromBase64String(vf.Crypto.VaultCiphertextB64);
        ct[0] ^= 0xFF;
        vf.Crypto.VaultCiphertextB64 = Convert.ToBase64String(ct);
        File.WriteAllText(vaultPath, Utilities.JsonHelper.Serialize(vf));

        Assert.Throws<InvalidOperationException>(() =>
            _vault.Unlock(vaultPath, usbSecret, pin));
    }

    // ── CRUD ─────────────────────────────────────────────────────────────

    [Fact]
    public void AddEntry_ThenReopen_EntryPersists()
    {
        var (vaultPath, usbSecret, pin) = CreateTestVault();
        _vault.Unlock(vaultPath, usbSecret, pin);

        var entry = new KeyEntry
        {
            Title = "GitHub Token",
            Category = "Token",
            SecretType = "Token",
            Secret = "ghp_supersecrettoken"
        };
        _vault.AddEntry(entry);
        _vault.Lock();

        // Reopen
        var vault2 = new VaultService(_crypto);
        vault2.Unlock(vaultPath, usbSecret, pin);

        Assert.Single(vault2.GetEntries());
        Assert.Equal("GitHub Token", vault2.GetEntries()[0].Title);
        Assert.Equal("ghp_supersecrettoken", vault2.GetEntries()[0].Secret);
    }

    [Fact]
    public void UpdateEntry_PersistsChange()
    {
        var (vaultPath, usbSecret, pin) = CreateTestVault();
        _vault.Unlock(vaultPath, usbSecret, pin);

        var entry = new KeyEntry
        {
            Title = "Original",
            Category = "API Key",
            SecretType = "API Key",
            Secret = "original_secret"
        };
        _vault.AddEntry(entry);

        var saved = _vault.GetEntries()[0];
        var updated = saved.Clone();
        updated.Title = "Updated";
        updated.Secret = "new_secret";
        _vault.UpdateEntry(updated);

        Assert.Equal("Updated", _vault.GetEntries()[0].Title);
        Assert.Equal("new_secret", _vault.GetEntries()[0].Secret);
    }

    [Fact]
    public void DeleteEntry_RemovesFromVault()
    {
        var (vaultPath, usbSecret, pin) = CreateTestVault();
        _vault.Unlock(vaultPath, usbSecret, pin);

        var entry = new KeyEntry
        {
            Title = "ToDelete",
            Category = "Other",
            SecretType = "Other",
            Secret = "secret123"
        };
        _vault.AddEntry(entry);
        string id = _vault.GetEntries()[0].Id;

        _vault.DeleteEntry(id);
        Assert.Empty(_vault.GetEntries());
    }

    // ── Lock ─────────────────────────────────────────────────────────────

    [Fact]
    public void Lock_ClearsUnlockedState()
    {
        var (vaultPath, usbSecret, pin) = CreateTestVault();
        _vault.Unlock(vaultPath, usbSecret, pin);
        Assert.True(_vault.IsUnlocked);

        _vault.Lock();
        Assert.False(_vault.IsUnlocked);
    }

    [Fact]
    public void GetEntries_WhenLocked_ThrowsInvalidOperation()
    {
        Assert.Throws<InvalidOperationException>(() => _vault.GetEntries());
    }
}
