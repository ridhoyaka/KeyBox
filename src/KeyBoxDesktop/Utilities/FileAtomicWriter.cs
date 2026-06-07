using System.IO;

namespace KeyBoxDesktop.Utilities;

/// <summary>
/// Writes data atomically: write to temp file → validate → replace target.
/// Ensures the original file is never overwritten until the new content is fully flushed.
/// </summary>
public static class FileAtomicWriter
{
    /// <summary>
    /// Writes <paramref name="data"/> to <paramref name="targetPath"/> atomically.
    /// </summary>
    /// <param name="targetPath">Final destination path.</param>
    /// <param name="data">Raw bytes to write.</param>
    /// <exception cref="IOException">Thrown if write or replace fails.</exception>
    public static void Write(string targetPath, byte[] data)
    {
        Guard.NotNullOrWhiteSpace(targetPath);
        Guard.NotNullOrEmpty(data);

        string dir = Path.GetDirectoryName(Path.GetFullPath(targetPath))
                     ?? throw new IOException("Direktori target tidak valid.");
        string tempPath = Path.Combine(dir, Path.GetRandomFileName() + ".tmp");

        try
        {
            // Write to temp file and flush completely
            using (var fs = new FileStream(tempPath, FileMode.Create, FileAccess.Write,
                       FileShare.None, bufferSize: 65536, useAsync: false))
            {
                fs.Write(data, 0, data.Length);
                fs.Flush(flushToDisk: true);
            }

            // Validate temp file was written correctly
            var written = File.ReadAllBytes(tempPath);
            if (written.Length != data.Length)
                throw new IOException("Validasi ukuran temporary file gagal.");

            // Atomic replace
            File.Move(tempPath, targetPath, overwrite: true);
        }
        catch
        {
            // Clean up temp file on failure; ignore secondary errors
            try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
            throw;
        }
    }

    /// <summary>
    /// Writes a string atomically using UTF-8 encoding.
    /// </summary>
    public static void WriteText(string targetPath, string content) =>
        Write(targetPath, System.Text.Encoding.UTF8.GetBytes(content));
}
