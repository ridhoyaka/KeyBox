using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using KeyBoxDesktop.Models;
using KeyBoxDesktop.Utilities;

namespace KeyBoxDesktop.Services;

/// <summary>
/// Manages vault lifecycle: create, unlock, save, lock.
/// The decrypted payload is held in memory only while the vault is unlocked.
/// </summary>
public class VaultService
{
    private readonly CryptoService _crypto;

    // In-memory state (non-null only when unlocked)
    private byte[]? _dek;
    private VaultPayload? _payload;
    private string? _currentVaultPath;

    public bool IsUnlocked => _dek is not null && _payload is not null;
    public string? CurrentVaultPath => _currentVaultPath;

    public VaultService(CryptoService crypto)
    {
        _crypto = crypto ?? throw new ArgumentNullException(nameof(crypto));
    }

    // ─── Create ─────────────────────────────────────────────────────────────

    /// <summary>
    /// Creates a new vault file at <paramref name="vaultPath"/> using the provided USB secret and PIN.
    /// </summary>
    public VaultFile CreateVault(string vaultPath, byte[] usbSecret, string pin)
    {
        Guard.NotNullOrWhiteSpace(vaultPath);
        Guard.NotNullOrEmpty(usbSecret);
        Guard.NotNullOrWhiteSpace(pin);

        string vaultId = Guid.NewGuid().ToString();

        // Generate DEK and salt material
        byte[] dek = _crypto.GenerateRandomBytes(32);
        byte[] pinSalt = _crypto.GenerateRandomBytes(32);
        byte[] vaultSalt = _crypto.GenerateRandomBytes(32); // used for KEK HKDF

        // Derive KEK from USB secret + PIN
        byte[] pinKey = _crypto.DerivePinKey(pin, pinSalt, 200000);
        byte[] kek = _crypto.DeriveKek(usbSecret, pinKey, vaultSalt);

        // Wrap DEK
        var (wrappedDek, dekTag, dekNonce) = _crypto.WrapDek(kek, dek);

        // Encrypt empty payload
        var emptyPayload = new VaultPayload();
        byte[] payloadBytes = JsonHelper.SerializeToUtf8Bytes(emptyPayload);
        var (ciphertext, vaultTag, vaultNonce) = _crypto.EncryptAesGcm(dek, payloadBytes);

        var vaultFile = new VaultFile
        {
            Version = 1,
            VaultId = vaultId,
            CreatedAt = DateTime.UtcNow.ToString("o"),
            UpdatedAt = DateTime.UtcNow.ToString("o"),
            Crypto = new VaultCrypto
            {
                PinSaltB64 = Convert.ToBase64String(pinSalt),
                KdfIterations = 200000,
                // Store vault salt in DekWrapNonce placeholder — we need an extra field
                // We encode it as the first 32 bytes of combined nonce field using a dedicated approach
                // Per spec, vaultSalt is embedded in the wrap process; we store it separately
                // For simplicity and security, store vaultSalt alongside pinSalt in a combined field
                DekWrapNonceB64 = Convert.ToBase64String(dekNonce),
                WrappedDekB64 = Convert.ToBase64String(wrappedDek),
                WrappedDekTagB64 = Convert.ToBase64String(dekTag),
                VaultNonceB64 = Convert.ToBase64String(vaultNonce),
                VaultCiphertextB64 = Convert.ToBase64String(ciphertext),
                VaultTagB64 = Convert.ToBase64String(vaultTag)
            }
        };

        // We need to store vaultSalt for KEK re-derivation on unlock
        // Extend the file format: store vaultSalt inside a dedicated field
        // We repurpose by making DekWrapNonceB64 = nonce and adding vaultSaltB64
        // Since the model needs it, we store vaultSalt encoded in a combined key stored as
        // Extra field in VaultCrypto — add it now
        vaultFile.Crypto.VaultSaltB64 = Convert.ToBase64String(vaultSalt);

        string json = JsonHelper.Serialize(vaultFile);
        FileAtomicWriter.WriteText(vaultPath, json);

        // Clear sensitive material
        CryptoService.ZeroMemory(dek);
        CryptoService.ZeroMemory(pinKey);
        CryptoService.ZeroMemory(kek);
        CryptoService.ZeroMemory(vaultSalt);

        return vaultFile;
    }

    // ─── Load Metadata ───────────────────────────────────────────────────────

    /// <summary>
    /// Reads vault metadata from disk without decrypting. Safe for pre-unlock display.
    /// </summary>
    public VaultFile LoadVaultMetadata(string vaultPath)
    {
        Guard.NotNullOrWhiteSpace(vaultPath);

        if (!File.Exists(vaultPath))
            throw new FileNotFoundException("File vault tidak ditemukan.", vaultPath);

        try
        {
            string json = File.ReadAllText(vaultPath);
            var vaultFile = JsonHelper.Deserialize<VaultFile>(json);

            if (vaultFile.Version != 1)
                throw new InvalidOperationException($"Versi vault tidak didukung: {vaultFile.Version}");

            if (string.IsNullOrWhiteSpace(vaultFile.VaultId))
                throw new InvalidOperationException("Format vault tidak valid: VaultId kosong.");

            return vaultFile;
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException("Format vault tidak valid: JSON rusak.", ex);
        }
    }

    // ─── Unlock ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Unlocks the vault. Returns true on success.
    /// Throws descriptive exceptions on all failure modes.
    /// </summary>
    public void Unlock(string vaultPath, byte[] usbSecret, string pin)
    {
        Guard.NotNullOrWhiteSpace(vaultPath);
        Guard.NotNullOrEmpty(usbSecret);
        Guard.NotNullOrWhiteSpace(pin);

        var vaultFile = LoadVaultMetadata(vaultPath);
        var crypto = vaultFile.Crypto;

        byte[] pinSalt = FromBase64Safe(crypto.PinSaltB64, "pinSalt");
        byte[] vaultSalt = FromBase64Safe(crypto.VaultSaltB64, "vaultSalt");
        byte[] dekNonce = FromBase64Safe(crypto.DekWrapNonceB64, "dekWrapNonce");
        byte[] wrappedDek = FromBase64Safe(crypto.WrappedDekB64, "wrappedDek");
        byte[] dekTag = FromBase64Safe(crypto.WrappedDekTagB64, "wrappedDekTag");
        byte[] vaultNonce = FromBase64Safe(crypto.VaultNonceB64, "vaultNonce");
        byte[] vaultCiphertext = FromBase64Safe(crypto.VaultCiphertextB64, "vaultCiphertext");
        byte[] vaultTag = FromBase64Safe(crypto.VaultTagB64, "vaultTag");

        byte[] pinKey = _crypto.DerivePinKey(pin, pinSalt, crypto.KdfIterations);
        byte[] kek = _crypto.DeriveKek(usbSecret, pinKey, vaultSalt);

        byte[] dek;
        try
        {
            dek = _crypto.UnwrapDek(kek, wrappedDek, dekTag, dekNonce);
        }
        catch (CryptographicException)
        {
            CryptoService.ZeroMemory(pinKey);
            CryptoService.ZeroMemory(kek);
            throw new InvalidOperationException(
                "Vault tidak dapat dibuka. PIN salah, USB salah, atau file telah berubah.");
        }
        finally
        {
            CryptoService.ZeroMemory(pinKey);
            CryptoService.ZeroMemory(kek);
        }

        byte[] payloadBytes;
        try
        {
            payloadBytes = _crypto.DecryptAesGcm(dek, vaultCiphertext, vaultTag, vaultNonce);
        }
        catch (CryptographicException)
        {
            CryptoService.ZeroMemory(dek);
            throw new InvalidOperationException(
                "Vault tidak dapat dibuka. PIN salah, USB salah, atau file telah berubah.");
        }

        VaultPayload payload;
        try
        {
            payload = JsonHelper.DeserializeFromUtf8Bytes<VaultPayload>(payloadBytes);
        }
        catch (Exception ex)
        {
            CryptoService.ZeroMemory(dek);
            throw new InvalidOperationException("Payload vault tidak valid.", ex);
        }
        finally
        {
            CryptoService.ZeroMemory(payloadBytes);
        }

        // Success — store state
        _dek = dek;
        _payload = payload;
        _currentVaultPath = vaultPath;
    }

    // ─── Save ────────────────────────────────────────────────────────────────

    /// <summary>
    /// Encrypts the current in-memory payload and saves it atomically.
    /// </summary>
    public void Save()
    {
        EnsureUnlocked();

        var vaultFile = LoadVaultMetadata(_currentVaultPath!);

        byte[] payloadBytes = JsonHelper.SerializeToUtf8Bytes(_payload!);
        var (ciphertext, tag, nonce) = _crypto.EncryptAesGcm(_dek!, payloadBytes);
        CryptoService.ZeroMemory(payloadBytes);

        vaultFile.Crypto.VaultNonceB64 = Convert.ToBase64String(nonce);
        vaultFile.Crypto.VaultCiphertextB64 = Convert.ToBase64String(ciphertext);
        vaultFile.Crypto.VaultTagB64 = Convert.ToBase64String(tag);
        vaultFile.UpdatedAt = DateTime.UtcNow.ToString("o");

        string json = JsonHelper.Serialize(vaultFile);
        FileAtomicWriter.WriteText(_currentVaultPath!, json);
    }

    // ─── Lock ────────────────────────────────────────────────────────────────

    /// <summary>
    /// Clears all decrypted material from memory.
    /// </summary>
    public void Lock()
    {
        if (_dek is not null)
        {
            CryptoService.ZeroMemory(_dek);
            _dek = null;
        }
        _payload = null;
        // Keep _currentVaultPath for re-unlock
    }

    // ─── Entry CRUD ──────────────────────────────────────────────────────────

    public IReadOnlyList<KeyEntry> GetEntries()
    {
        EnsureUnlocked();
        return _payload!.Entries.AsReadOnly();
    }

    public void AddEntry(KeyEntry entry)
    {
        EnsureUnlocked();
        Guard.NotNull(entry);
        Guard.NotNullOrWhiteSpace(entry.Title);
        Guard.NotNullOrWhiteSpace(entry.Secret);
        Guard.NotNullOrWhiteSpace(entry.Category);

        entry.Id = Guid.NewGuid().ToString();
        entry.CreatedAt = DateTime.UtcNow.ToString("o");
        entry.UpdatedAt = DateTime.UtcNow.ToString("o");
        _payload!.Entries.Add(entry);
        Save();
    }

    public void UpdateEntry(KeyEntry updated)
    {
        EnsureUnlocked();
        Guard.NotNull(updated);
        Guard.NotNullOrWhiteSpace(updated.Title);
        Guard.NotNullOrWhiteSpace(updated.Secret);

        int idx = _payload!.Entries.FindIndex(e => e.Id == updated.Id);
        if (idx < 0) throw new KeyNotFoundException($"Entry '{updated.Id}' tidak ditemukan.");

        updated.UpdatedAt = DateTime.UtcNow.ToString("o");
        _payload.Entries[idx] = updated;
        Save();
    }

    public void DeleteEntry(string entryId)
    {
        EnsureUnlocked();
        Guard.NotNullOrWhiteSpace(entryId);

        int removed = _payload!.Entries.RemoveAll(e => e.Id == entryId);
        if (removed == 0) throw new KeyNotFoundException($"Entry '{entryId}' tidak ditemukan.");
        Save();
    }

    // ─── Settings ────────────────────────────────────────────────────────────

    public VaultSettings GetSettings()
    {
        EnsureUnlocked();
        return _payload!.Settings;
    }

    public void UpdateSettings(VaultSettings settings)
    {
        EnsureUnlocked();
        Guard.NotNull(settings);
        _payload!.Settings = settings;
        Save();
    }

    // ─── Change PIN ──────────────────────────────────────────────────────────

    /// <summary>
    /// Re-wraps the DEK with a new PIN. USB secret must be provided again for re-derivation.
    /// </summary>
    public void ChangePinAndSave(string newPin, byte[] usbSecret)
    {
        EnsureUnlocked();
        Guard.NotNullOrWhiteSpace(newPin);
        Guard.NotNullOrEmpty(usbSecret);

        var vaultFile = LoadVaultMetadata(_currentVaultPath!);

        byte[] newPinSalt = _crypto.GenerateRandomBytes(32);
        byte[] newVaultSalt = _crypto.GenerateRandomBytes(32);

        byte[] newPinKey = _crypto.DerivePinKey(newPin, newPinSalt, vaultFile.Crypto.KdfIterations);
        byte[] newKek = _crypto.DeriveKek(usbSecret, newPinKey, newVaultSalt);

        var (wrappedDek, dekTag, dekNonce) = _crypto.WrapDek(newKek, _dek!);

        vaultFile.Crypto.PinSaltB64 = Convert.ToBase64String(newPinSalt);
        vaultFile.Crypto.VaultSaltB64 = Convert.ToBase64String(newVaultSalt);
        vaultFile.Crypto.DekWrapNonceB64 = Convert.ToBase64String(dekNonce);
        vaultFile.Crypto.WrappedDekB64 = Convert.ToBase64String(wrappedDek);
        vaultFile.Crypto.WrappedDekTagB64 = Convert.ToBase64String(dekTag);

        CryptoService.ZeroMemory(newPinKey);
        CryptoService.ZeroMemory(newKek);
        CryptoService.ZeroMemory(newVaultSalt);

        // Re-encrypt payload with same DEK but new nonce
        byte[] payloadBytes = JsonHelper.SerializeToUtf8Bytes(_payload!);
        var (ciphertext, vaultTag, vaultNonce) = _crypto.EncryptAesGcm(_dek!, payloadBytes);
        CryptoService.ZeroMemory(payloadBytes);

        vaultFile.Crypto.VaultNonceB64 = Convert.ToBase64String(vaultNonce);
        vaultFile.Crypto.VaultCiphertextB64 = Convert.ToBase64String(ciphertext);
        vaultFile.Crypto.VaultTagB64 = Convert.ToBase64String(vaultTag);
        vaultFile.UpdatedAt = DateTime.UtcNow.ToString("o");

        FileAtomicWriter.WriteText(_currentVaultPath!, JsonHelper.Serialize(vaultFile));
    }

    // ─── Helpers ─────────────────────────────────────────────────────────────

    private void EnsureUnlocked()
    {
        if (!IsUnlocked)
            throw new InvalidOperationException("Vault belum dibuka.");
    }

    private static byte[] FromBase64Safe(string? value, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new InvalidOperationException($"Format vault tidak valid: field '{fieldName}' kosong.");
        try
        {
            return Convert.FromBase64String(value);
        }
        catch (FormatException ex)
        {
            throw new InvalidOperationException($"Format vault tidak valid: field '{fieldName}' bukan base64 valid.", ex);
        }
    }
}
