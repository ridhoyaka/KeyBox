using System.Text.Json.Serialization;

namespace KeyBoxDesktop.Models;

/// <summary>
/// Decrypted inner payload of the vault. This object only lives in memory while unlocked.
/// </summary>
public class VaultPayload
{
    [JsonPropertyName("version")]
    public int Version { get; set; } = 1;

    [JsonPropertyName("entries")]
    public List<KeyEntry> Entries { get; set; } = new();

    [JsonPropertyName("settings")]
    public VaultSettings Settings { get; set; } = new();
}

/// <summary>
/// Per-vault user settings stored inside the encrypted payload.
/// </summary>
public class VaultSettings
{
    [JsonPropertyName("autoLockMinutes")]
    public int AutoLockMinutes { get; set; } = 5;

    [JsonPropertyName("clipboardClearSeconds")]
    public int ClipboardClearSeconds { get; set; } = 30;

    [JsonPropertyName("maskSecretsByDefault")]
    public bool MaskSecretsByDefault { get; set; } = true;
}
