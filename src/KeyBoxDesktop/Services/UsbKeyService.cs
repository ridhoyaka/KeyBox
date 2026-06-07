using System.IO;
using KeyBoxDesktop.Models;
using KeyBoxDesktop.Utilities;

namespace KeyBoxDesktop.Services;

/// <summary>
/// Detects removable USB drives, creates and reads keybox_device.key files.
/// </summary>
public class UsbKeyService
{
    private const string KeyFileName = "keybox_device.key";
    private const string KeyFolder = "KeyBox";

    // ─── Drive Detection ────────────────────────────────────────────────────

    /// <summary>Returns all available removable drive root paths.</summary>
    public IReadOnlyList<string> GetRemovableDrives()
    {
        return DriveInfo.GetDrives()
            .Where(d => d.IsReady && d.DriveType == DriveType.Removable)
            .Select(d => d.RootDirectory.FullName)
            .ToList();
    }

    // ─── Create ─────────────────────────────────────────────────────────────

    /// <summary>
    /// Creates a keybox_device.key file on the specified USB drive root.
    /// </summary>
    public string CreateUsbKey(string driveRoot, string vaultId, byte[] deviceSecret)
    {
        Guard.NotNullOrWhiteSpace(driveRoot);
        Guard.NotNullOrWhiteSpace(vaultId);
        Guard.NotNullOrEmpty(deviceSecret);

        string folderPath = Path.Combine(driveRoot.TrimEnd('\\', '/'), KeyFolder);
        Directory.CreateDirectory(folderPath);

        var keyFile = new UsbKeyFile
        {
            Version = 1,
            AppName = "KeyBox Desktop",
            VaultId = vaultId,
            KeyId = Guid.NewGuid().ToString(),
            CreatedAt = DateTime.UtcNow.ToString("o"),
            DeviceSecretB64 = Convert.ToBase64String(deviceSecret)
        };

        string filePath = Path.Combine(folderPath, KeyFileName);
        FileAtomicWriter.WriteText(filePath, JsonHelper.Serialize(keyFile));
        return filePath;
    }

    // ─── Find ────────────────────────────────────────────────────────────────

    /// <summary>
    /// Searches all removable drives for a keybox_device.key matching the given vaultId.
    /// Returns null if not found.
    /// </summary>
    public UsbKeyFile? FindUsbKey(string vaultId)
    {
        Guard.NotNullOrWhiteSpace(vaultId);

        foreach (var drive in GetRemovableDrives())
        {
            var keyFile = TryReadKeyFile(Path.Combine(drive, KeyFolder, KeyFileName));
            if (keyFile?.VaultId == vaultId) return keyFile;

            // Also check drive root directly
            keyFile = TryReadKeyFile(Path.Combine(drive, KeyFileName));
            if (keyFile?.VaultId == vaultId) return keyFile;
        }

        return null;
    }

    /// <summary>
    /// Reads a USB key from a specific path (used when user manually selects file).
    /// </summary>
    public UsbKeyFile? ReadKeyFileFromPath(string path)
    {
        Guard.NotNullOrWhiteSpace(path);
        return TryReadKeyFile(path);
    }

    // ─── Copy USB Key ────────────────────────────────────────────────────────

    /// <summary>
    /// Copies an existing USB key to a second USB drive (backup USB key feature).
    /// </summary>
    public string CopyUsbKey(UsbKeyFile source, string targetDriveRoot)
    {
        Guard.NotNull(source);
        Guard.NotNullOrWhiteSpace(targetDriveRoot);

        string folderPath = Path.Combine(targetDriveRoot.TrimEnd('\\', '/'), KeyFolder);
        Directory.CreateDirectory(folderPath);

        string filePath = Path.Combine(folderPath, KeyFileName);
        FileAtomicWriter.WriteText(filePath, JsonHelper.Serialize(source));
        return filePath;
    }

    // ─── Private Helpers ─────────────────────────────────────────────────────

    private static UsbKeyFile? TryReadKeyFile(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            var json = File.ReadAllText(path);
            return JsonHelper.Deserialize<UsbKeyFile>(json);
        }
        catch
        {
            return null;
        }
    }
}
