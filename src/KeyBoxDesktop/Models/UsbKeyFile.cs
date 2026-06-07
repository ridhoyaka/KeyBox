using System.Text.Json.Serialization;

namespace KeyBoxDesktop.Models;

/// <summary>
/// Structure of the keybox_device.key file stored on the USB drive.
/// </summary>
public class UsbKeyFile
{
    [JsonPropertyName("version")]
    public int Version { get; set; } = 1;

    [JsonPropertyName("appName")]
    public string AppName { get; set; } = "KeyBox Desktop";

    [JsonPropertyName("vaultId")]
    public string VaultId { get; set; } = string.Empty;

    [JsonPropertyName("keyId")]
    public string KeyId { get; set; } = string.Empty;

    [JsonPropertyName("createdAt")]
    public string CreatedAt { get; set; } = string.Empty;

    /// <summary>
    /// Random 32-byte USB secret encoded as base64.
    /// This is the physical factor of authentication.
    /// </summary>
    [JsonPropertyName("deviceSecretB64")]
    public string DeviceSecretB64 { get; set; } = string.Empty;
}
