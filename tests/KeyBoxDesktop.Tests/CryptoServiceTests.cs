using System.Security.Cryptography;
using KeyBoxDesktop.Services;
using Xunit;

namespace KeyBoxDesktop.Tests;

public class CryptoServiceTests
{
    private readonly CryptoService _sut = new();

    // ── GenerateRandomBytes ───────────────────────────────────────────────

    [Fact]
    public void GenerateRandomBytes_ReturnsCorrectLength()
    {
        var bytes = _sut.GenerateRandomBytes(32);
        Assert.Equal(32, bytes.Length);
    }

    [Fact]
    public void GenerateRandomBytes_TwoCallsProduceDifferentValues()
    {
        var a = _sut.GenerateRandomBytes(32);
        var b = _sut.GenerateRandomBytes(32);
        Assert.False(a.SequenceEqual(b), "Two random byte arrays should not be equal.");
    }

    // ── AES-GCM Encrypt / Decrypt ─────────────────────────────────────────

    [Fact]
    public void EncryptThenDecrypt_RoundTrip_Succeeds()
    {
        byte[] key = _sut.GenerateRandomBytes(32);
        byte[] plaintext = System.Text.Encoding.UTF8.GetBytes("Hello KeyBox!");

        var (ciphertext, tag, nonce) = _sut.EncryptAesGcm(key, plaintext);
        byte[] decrypted = _sut.DecryptAesGcm(key, ciphertext, tag, nonce);

        Assert.Equal(plaintext, decrypted);
    }

    [Fact]
    public void Decrypt_WithTamperedTag_ThrowsCryptographicException()
    {
        byte[] key = _sut.GenerateRandomBytes(32);
        byte[] plaintext = System.Text.Encoding.UTF8.GetBytes("Sensitive data");

        var (ciphertext, tag, nonce) = _sut.EncryptAesGcm(key, plaintext);

        // Tamper the tag
        tag[0] ^= 0xFF;

        Assert.ThrowsAny<CryptographicException>(() =>
            _sut.DecryptAesGcm(key, ciphertext, tag, nonce));
    }

    [Fact]
    public void Decrypt_WithTamperedCiphertext_ThrowsCryptographicException()
    {
        byte[] key = _sut.GenerateRandomBytes(32);
        byte[] plaintext = System.Text.Encoding.UTF8.GetBytes("Sensitive data");

        var (ciphertext, tag, nonce) = _sut.EncryptAesGcm(key, plaintext);
        ciphertext[0] ^= 0xFF;

        Assert.ThrowsAny<CryptographicException>(() =>
            _sut.DecryptAesGcm(key, ciphertext, tag, nonce));
    }

    [Fact]
    public void Decrypt_WithWrongKey_ThrowsCryptographicException()
    {
        byte[] key1 = _sut.GenerateRandomBytes(32);
        byte[] key2 = _sut.GenerateRandomBytes(32);
        byte[] plaintext = System.Text.Encoding.UTF8.GetBytes("Secret");

        var (ciphertext, tag, nonce) = _sut.EncryptAesGcm(key1, plaintext);

        Assert.ThrowsAny<CryptographicException>(() =>
            _sut.DecryptAesGcm(key2, ciphertext, tag, nonce));
    }

    [Fact]
    public void Encrypt_EachCallProducesDifferentNonce()
    {
        byte[] key = _sut.GenerateRandomBytes(32);
        byte[] plaintext = System.Text.Encoding.UTF8.GetBytes("Same plaintext");

        var (_, _, nonce1) = _sut.EncryptAesGcm(key, plaintext);
        var (_, _, nonce2) = _sut.EncryptAesGcm(key, plaintext);

        Assert.False(nonce1.SequenceEqual(nonce2), "Nonces should be unique per encryption.");
    }

    // ── PIN KDF ───────────────────────────────────────────────────────────

    [Fact]
    public void DerivePinKey_SamePinAndSalt_ProducesSameKey()
    {
        byte[] salt = _sut.GenerateRandomBytes(32);
        byte[] key1 = _sut.DerivePinKey("MyPin123", salt, 10000);
        byte[] key2 = _sut.DerivePinKey("MyPin123", salt, 10000);
        Assert.Equal(key1, key2);
    }

    [Fact]
    public void DerivePinKey_DifferentPin_ProducesDifferentKey()
    {
        byte[] salt = _sut.GenerateRandomBytes(32);
        byte[] key1 = _sut.DerivePinKey("PinA", salt, 10000);
        byte[] key2 = _sut.DerivePinKey("PinB", salt, 10000);
        Assert.NotEqual(key1, key2);
    }

    [Fact]
    public void DerivePinKey_DifferentSalt_ProducesDifferentKey()
    {
        byte[] salt1 = _sut.GenerateRandomBytes(32);
        byte[] salt2 = _sut.GenerateRandomBytes(32);
        byte[] key1 = _sut.DerivePinKey("SamePin", salt1, 10000);
        byte[] key2 = _sut.DerivePinKey("SamePin", salt2, 10000);
        Assert.NotEqual(key1, key2);
    }

    [Fact]
    public void DerivePinKey_Returns32Bytes()
    {
        byte[] salt = _sut.GenerateRandomBytes(32);
        byte[] key = _sut.DerivePinKey("TestPin", salt, 10000);
        Assert.Equal(32, key.Length);
    }

    // ── KEK ──────────────────────────────────────────────────────────────

    [Fact]
    public void DeriveKek_SameInputs_ProducesSameKek()
    {
        byte[] usbSecret = _sut.GenerateRandomBytes(32);
        byte[] pinKey = _sut.GenerateRandomBytes(32);
        byte[] vaultSalt = _sut.GenerateRandomBytes(32);

        byte[] kek1 = _sut.DeriveKek(usbSecret, pinKey, vaultSalt);
        byte[] kek2 = _sut.DeriveKek(usbSecret, pinKey, vaultSalt);

        Assert.Equal(kek1, kek2);
    }

    [Fact]
    public void DeriveKek_DifferentUsbSecret_ProducesDifferentKek()
    {
        byte[] usb1 = _sut.GenerateRandomBytes(32);
        byte[] usb2 = _sut.GenerateRandomBytes(32);
        byte[] pinKey = _sut.GenerateRandomBytes(32);
        byte[] vaultSalt = _sut.GenerateRandomBytes(32);

        byte[] kek1 = _sut.DeriveKek(usb1, pinKey, vaultSalt);
        byte[] kek2 = _sut.DeriveKek(usb2, pinKey, vaultSalt);

        Assert.NotEqual(kek1, kek2);
    }

    // ── DEK Wrap / Unwrap ─────────────────────────────────────────────────

    [Fact]
    public void WrapThenUnwrapDek_RoundTrip_Succeeds()
    {
        byte[] kek = _sut.GenerateRandomBytes(32);
        byte[] dek = _sut.GenerateRandomBytes(32);

        var (wrappedDek, tag, nonce) = _sut.WrapDek(kek, dek);
        byte[] unwrapped = _sut.UnwrapDek(kek, wrappedDek, tag, nonce);

        Assert.Equal(dek, unwrapped);
    }

    [Fact]
    public void UnwrapDek_WithWrongKek_ThrowsCryptographicException()
    {
        byte[] kek1 = _sut.GenerateRandomBytes(32);
        byte[] kek2 = _sut.GenerateRandomBytes(32);
        byte[] dek = _sut.GenerateRandomBytes(32);

        var (wrappedDek, tag, nonce) = _sut.WrapDek(kek1, dek);

        Assert.ThrowsAny<CryptographicException>(() =>
            _sut.UnwrapDek(kek2, wrappedDek, tag, nonce));
    }
}
