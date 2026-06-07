using System.Security.Cryptography;
using KeyBoxDesktop.Utilities;

namespace KeyBoxDesktop.Services;

/// <summary>
/// All cryptographic operations: AES-256-GCM encrypt/decrypt, PBKDF2 key derivation,
/// KEK formation, DEK wrap/unwrap. No secrets are written to logs.
/// </summary>
public class CryptoService
{
    private const int KeySizeBytes = 32;   // 256 bit
    private const int NonceSizeBytes = 12; // 96 bit – GCM standard
    private const int TagSizeBytes = 16;   // 128 bit

    // ─── Random ─────────────────────────────────────────────────────────────

    /// <summary>Generates cryptographically secure random bytes.</summary>
    public byte[] GenerateRandomBytes(int count)
    {
        Guard.InRange(count, 1, 1024);
        return RandomNumberGenerator.GetBytes(count);
    }

    // ─── AES-256-GCM ────────────────────────────────────────────────────────

    /// <summary>
    /// Encrypts <paramref name="plaintext"/> using AES-256-GCM.
    /// Returns (ciphertext, tag, nonce). Nonce is randomly generated per call.
    /// </summary>
    public (byte[] Ciphertext, byte[] Tag, byte[] Nonce) EncryptAesGcm(
        byte[] key, byte[] plaintext)
    {
        Guard.NotNullOrEmpty(key);
        Guard.NotNullOrEmpty(plaintext);

        if (key.Length != KeySizeBytes)
            throw new CryptographicException($"Key harus {KeySizeBytes} byte.");

        byte[] nonce = GenerateRandomBytes(NonceSizeBytes);
        byte[] ciphertext = new byte[plaintext.Length];
        byte[] tag = new byte[TagSizeBytes];

        using var aes = new AesGcm(key, TagSizeBytes);
        aes.Encrypt(nonce, plaintext, ciphertext, tag);

        return (ciphertext, tag, nonce);
    }

    /// <summary>
    /// Decrypts <paramref name="ciphertext"/> using AES-256-GCM.
    /// Throws <see cref="CryptographicException"/> if the tag is invalid.
    /// </summary>
    public byte[] DecryptAesGcm(byte[] key, byte[] ciphertext, byte[] tag, byte[] nonce)
    {
        Guard.NotNullOrEmpty(key);
        Guard.NotNullOrEmpty(ciphertext);
        Guard.NotNullOrEmpty(tag);
        Guard.NotNullOrEmpty(nonce);

        if (key.Length != KeySizeBytes)
            throw new CryptographicException($"Key harus {KeySizeBytes} byte.");
        if (tag.Length != TagSizeBytes)
            throw new CryptographicException($"Tag harus {TagSizeBytes} byte.");
        if (nonce.Length != NonceSizeBytes)
            throw new CryptographicException($"Nonce harus {NonceSizeBytes} byte.");

        byte[] plaintext = new byte[ciphertext.Length];
        using var aes = new AesGcm(key, TagSizeBytes);

        // AesGcm.Decrypt throws AuthenticationTagMismatchException if tag is invalid
        aes.Decrypt(nonce, ciphertext, tag, plaintext);

        return plaintext;
    }

    // ─── KDF ────────────────────────────────────────────────────────────────

    /// <summary>
    /// Derives a 32-byte key from the user PIN using PBKDF2-SHA256.
    /// </summary>
    public byte[] DerivePinKey(string pin, byte[] salt, int iterations)
    {
        Guard.NotNullOrWhiteSpace(pin);
        Guard.NotNullOrEmpty(salt);
        Guard.InRange(iterations, 10000, 10_000_000);

        return Rfc2898DeriveBytes.Pbkdf2(
            pin,
            salt,
            iterations,
            HashAlgorithmName.SHA256,
            KeySizeBytes);
    }

    // ─── KEK ────────────────────────────────────────────────────────────────

    /// <summary>
    /// Combines USB secret and PIN-derived key into a 32-byte Key Encryption Key.
    /// Uses HKDF-SHA256 with both materials as IKM concatenated.
    /// </summary>
    public byte[] DeriveKek(byte[] usbSecret, byte[] pinKey, byte[] vaultSalt)
    {
        Guard.NotNullOrEmpty(usbSecret);
        Guard.NotNullOrEmpty(pinKey);
        Guard.NotNullOrEmpty(vaultSalt);

        // Concatenate USB secret + PIN key as IKM for HKDF
        byte[] ikm = new byte[usbSecret.Length + pinKey.Length];
        Buffer.BlockCopy(usbSecret, 0, ikm, 0, usbSecret.Length);
        Buffer.BlockCopy(pinKey, 0, ikm, usbSecret.Length, pinKey.Length);

        byte[] kek = HKDF.DeriveKey(
            HashAlgorithmName.SHA256,
            ikm,
            KeySizeBytes,
            salt: vaultSalt,
            info: System.Text.Encoding.UTF8.GetBytes("KeyBox-KEK-v1"));

        // Clear IKM from memory
        CryptographicOperations.ZeroMemory(ikm);

        return kek;
    }

    // ─── DEK Wrap / Unwrap ──────────────────────────────────────────────────

    /// <summary>
    /// Encrypts <paramref name="dek"/> using <paramref name="kek"/> (AES-256-GCM).
    /// Returns (wrappedDek, tag, nonce).
    /// </summary>
    public (byte[] WrappedDek, byte[] Tag, byte[] Nonce) WrapDek(byte[] kek, byte[] dek)
    {
        Guard.NotNullOrEmpty(kek);
        Guard.NotNullOrEmpty(dek);
        return EncryptAesGcm(kek, dek);
    }

    /// <summary>
    /// Decrypts wrapped DEK using KEK. Throws on authentication failure.
    /// </summary>
    public byte[] UnwrapDek(byte[] kek, byte[] wrappedDek, byte[] tag, byte[] nonce)
    {
        Guard.NotNullOrEmpty(kek);
        Guard.NotNullOrEmpty(wrappedDek);
        return DecryptAesGcm(kek, wrappedDek, tag, nonce);
    }

    // ─── Helpers ────────────────────────────────────────────────────────────

    /// <summary>Securely zeros a byte array in memory.</summary>
    public static void ZeroMemory(byte[] data) =>
        CryptographicOperations.ZeroMemory(data);
}
