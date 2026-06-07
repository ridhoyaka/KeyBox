using System.Text.Json.Serialization;

namespace KeyBoxDesktop.Models;

/// <summary>
/// Root structure of the .kbx vault file (non-secret metadata + encrypted payload).
/// </summary>
public class VaultFile
{
    [JsonPropertyName("version")]
    public int Version { get; set; } = 1;

    [JsonPropertyName("appName")]
    public string AppName { get; set; } = "KeyBox Desktop";

    [JsonPropertyName("vaultId")]
    public string VaultId { get; set; } = string.Empty;

    [JsonPropertyName("createdAt")]
    public string CreatedAt { get; set; } = string.Empty;

    [JsonPropertyName("updatedAt")]
    public string UpdatedAt { get; set; } = string.Empty;

    [JsonPropertyName("crypto")]
    public VaultCrypto Crypto { get; set; } = new();
}

/// <summary>
/// Cryptographic metadata stored in the vault file header.
/// None of these fields contain plaintext secrets.
/// </summary>
public class VaultCrypto
{
    [JsonPropertyName("algorithm")]
    public string Algorithm { get; set; } = "AES-256-GCM";

    [JsonPropertyName("kdf")]
    public string Kdf { get; set; } = "PBKDF2-SHA256";

    /// <summary>Salt used for PIN key derivation (base64).</summary>
    [JsonPropertyName("pinSaltB64")]
    public string PinSaltB64 { get; set; } = string.Empty;

    [JsonPropertyName("kdfIterations")]
    public int KdfIterations { get; set; } = 200000;

    /// <summary>Nonce used when wrapping DEK (base64).</summary>
    [JsonPropertyName("dekWrapNonceB64")]
    public string DekWrapNonceB64 { get; set; } = string.Empty;

    /// <summary>Encrypted DEK (base64).</summary>
    [JsonPropertyName("wrappedDekB64")]
    public string WrappedDekB64 { get; set; } = string.Empty;

    /// <summary>AES-GCM authentication tag for wrapped DEK (base64).</summary>
    [JsonPropertyName("wrappedDekTagB64")]
    public string WrappedDekTagB64 { get; set; } = string.Empty;

    /// <summary>Nonce used when encrypting the vault payload (base64).</summary>
    [JsonPropertyName("vaultNonceB64")]
    public string VaultNonceB64 { get; set; } = string.Empty;

    /// <summary>Encrypted vault payload JSON (base64).</summary>
    [JsonPropertyName("vaultCiphertextB64")]
    public string VaultCiphertextB64 { get; set; } = string.Empty;

    /// <summary>AES-GCM authentication tag for vault payload (base64).</summary>
    [JsonPropertyName("vaultTagB64")]
    public string VaultTagB64 { get; set; } = string.Empty;

    /// <summary>Salt used for HKDF KEK derivation (base64).</summary>
    [JsonPropertyName("vaultSaltB64")]
    public string VaultSaltB64 { get; set; } = string.Empty;
}
