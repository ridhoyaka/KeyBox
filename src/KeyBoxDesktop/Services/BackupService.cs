using System.IO;
using KeyBoxDesktop.Models;
using KeyBoxDesktop.Utilities;

namespace KeyBoxDesktop.Services;

/// <summary>
/// Creates and restores encrypted vault backups.
/// Backup files are identical copies of the vault (.kbx.bak) — they remain encrypted.
/// </summary>
public class BackupService
{
    private readonly VaultService _vault;

    public BackupService(VaultService vault)
    {
        _vault = vault ?? throw new ArgumentNullException(nameof(vault));
    }

    // ─── Create Backup ───────────────────────────────────────────────────────

    /// <summary>
    /// Creates an encrypted backup of the current vault file in the specified folder.
    /// Returns the backup file path.
    /// </summary>
    public string CreateBackup(string backupFolder)
    {
        Guard.NotNullOrWhiteSpace(backupFolder);

        if (_vault.CurrentVaultPath is null)
            throw new InvalidOperationException("Tidak ada vault yang terbuka.");

        if (!File.Exists(_vault.CurrentVaultPath))
            throw new FileNotFoundException("File vault tidak ditemukan.", _vault.CurrentVaultPath);

        Directory.CreateDirectory(backupFolder);

        string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        string backupFileName = $"KeyBox_Backup_{timestamp}.kbx.bak";
        string backupPath = Path.Combine(backupFolder, backupFileName);

        // Copy the vault file bytes — it's already encrypted, no plaintext risk
        byte[] vaultBytes = File.ReadAllBytes(_vault.CurrentVaultPath);
        FileAtomicWriter.Write(backupPath, vaultBytes);

        return backupPath;
    }

    // ─── Validate Backup ─────────────────────────────────────────────────────

    /// <summary>
    /// Validates that a backup file is a well-formed vault file.
    /// Does NOT decrypt. Returns the vault metadata for display.
    /// </summary>
    public VaultFile ValidateBackup(string backupPath)
    {
        Guard.NotNullOrWhiteSpace(backupPath);

        if (!File.Exists(backupPath))
            throw new FileNotFoundException("File backup tidak ditemukan.", backupPath);

        try
        {
            string json = File.ReadAllText(backupPath);
            var vaultFile = JsonHelper.Deserialize<VaultFile>(json);

            if (vaultFile.Version != 1)
                throw new InvalidOperationException($"Versi backup tidak didukung: {vaultFile.Version}");

            if (string.IsNullOrWhiteSpace(vaultFile.VaultId))
                throw new InvalidOperationException("Format backup tidak valid.");

            return vaultFile;
        }
        catch (Exception ex) when (ex is not InvalidOperationException and not FileNotFoundException)
        {
            throw new InvalidOperationException("File backup tidak valid atau rusak.", ex);
        }
    }

    // ─── Restore Backup ──────────────────────────────────────────────────────

    /// <summary>
    /// Restores a backup file to the specified destination path.
    /// The backup must be validated (and optionally unlockable) before restore.
    /// </summary>
    public void RestoreBackup(string backupPath, string destinationPath)
    {
        Guard.NotNullOrWhiteSpace(backupPath);
        Guard.NotNullOrWhiteSpace(destinationPath);

        // Validate first
        ValidateBackup(backupPath);

        byte[] backupBytes = File.ReadAllBytes(backupPath);
        FileAtomicWriter.Write(destinationPath, backupBytes);
    }
}
