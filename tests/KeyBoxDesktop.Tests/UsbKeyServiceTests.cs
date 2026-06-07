using KeyBoxDesktop.Services;
using Xunit;

namespace KeyBoxDesktop.Tests;

public class UsbKeyServiceTests : IDisposable
{
    private readonly UsbKeyService _sut = new();
    private readonly CryptoService _crypto = new();
    private readonly string _tempDir;

    public UsbKeyServiceTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "KeyBoxUsbTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }

    [Fact]
    public void CreateUsbKey_WritesFileToExpectedLocation()
    {
        string vaultId = Guid.NewGuid().ToString();
        byte[] secret = _crypto.GenerateRandomBytes(32);

        string filePath = _sut.CreateUsbKey(_tempDir, vaultId, secret);

        Assert.True(File.Exists(filePath));
    }

    [Fact]
    public void ReadKeyFileFromPath_ReturnsCorrectData()
    {
        string vaultId = Guid.NewGuid().ToString();
        byte[] secret = _crypto.GenerateRandomBytes(32);
        string filePath = _sut.CreateUsbKey(_tempDir, vaultId, secret);

        var keyFile = _sut.ReadKeyFileFromPath(filePath);

        Assert.NotNull(keyFile);
        Assert.Equal(vaultId, keyFile!.VaultId);
        Assert.Equal(Convert.ToBase64String(secret), keyFile.DeviceSecretB64);
    }

    [Fact]
    public void ReadKeyFileFromPath_NonExistentFile_ReturnsNull()
    {
        var result = _sut.ReadKeyFileFromPath(Path.Combine(_tempDir, "nonexistent.key"));
        Assert.Null(result);
    }

    [Fact]
    public void CopyUsbKey_CreatesFileOnTargetDrive()
    {
        string vaultId = Guid.NewGuid().ToString();
        byte[] secret = _crypto.GenerateRandomBytes(32);
        string sourcePath = _sut.CreateUsbKey(_tempDir, vaultId, secret);
        var sourceKey = _sut.ReadKeyFileFromPath(sourcePath)!;

        string targetDir = Path.Combine(_tempDir, "USB2");
        Directory.CreateDirectory(targetDir);

        string copiedPath = _sut.CopyUsbKey(sourceKey, targetDir);
        var copiedKey = _sut.ReadKeyFileFromPath(copiedPath);

        Assert.NotNull(copiedKey);
        Assert.Equal(vaultId, copiedKey!.VaultId);
        Assert.Equal(sourceKey.DeviceSecretB64, copiedKey.DeviceSecretB64);
    }
}
