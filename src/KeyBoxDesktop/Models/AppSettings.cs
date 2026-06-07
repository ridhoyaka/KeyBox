namespace KeyBoxDesktop.Models;

/// <summary>
/// Application-level settings that persist across sessions (non-secret, stored in AppData).
/// </summary>
public class AppSettings
{
    /// <summary>Path to the last opened vault file.</summary>
    public string LastVaultPath { get; set; } = string.Empty;

    /// <summary>Application version.</summary>
    public string AppVersion { get; set; } = "1.0.0";
}
