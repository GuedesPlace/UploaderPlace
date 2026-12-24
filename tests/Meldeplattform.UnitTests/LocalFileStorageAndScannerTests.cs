using Meldeplattform.Application.Files;
using Meldeplattform.Infrastructure.Files;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Meldeplattform.UnitTests;

public sealed class LocalFileStorageAndScannerTests
{
    [Fact]
    public async Task MoveToActive_ThrowsWhenQuarantineFileIsMissing()
    {
        var rootPath = CreateTempDirectory();
        try
        {
            var storage = CreateStorage(rootPath);

            await Assert.ThrowsAsync<FileNotFoundException>(() =>
                storage.MoveToActiveAsync(Guid.NewGuid().ToString("N")));
        }
        finally
        {
            Directory.Delete(rootPath, recursive: true);
        }
    }

    [Fact]
    public async Task MoveToActive_DoesNotOverwriteExistingActiveFile()
    {
        var rootPath = CreateTempDirectory();
        try
        {
            var storage = CreateStorage(rootPath);
            var key = Guid.NewGuid().ToString("N");

            await storage.WriteToQuarantineAsync(
                new MemoryStream([1, 2, 3]),
                key);
            File.WriteAllBytes(Path.Combine(rootPath, "active", key + ".bin"), [9, 9, 9]);

            await Assert.ThrowsAsync<IOException>(() => storage.MoveToActiveAsync(key));
            Assert.True(File.Exists(Path.Combine(rootPath, "quarantine", key + ".bin")));
            Assert.True(File.Exists(Path.Combine(rootPath, "active", key + ".bin")));
        }
        finally
        {
            Directory.Delete(rootPath, recursive: true);
        }
    }

    [Fact]
    public async Task DeleteQuarantineArtifacts_DoesNotDeleteActiveFile()
    {
        var rootPath = CreateTempDirectory();
        try
        {
            var storage = CreateStorage(rootPath);
            var key = Guid.NewGuid().ToString("N");

            await storage.WriteToQuarantineAsync(new MemoryStream([4, 5, 6]), key);
            await storage.MoveToActiveAsync(key);
            await storage.DeleteQuarantineArtifactsAsync(key);

            Assert.True(File.Exists(Path.Combine(rootPath, "active", key + ".bin")));
            Assert.False(File.Exists(Path.Combine(rootPath, "quarantine", key + ".bin")));
            Assert.False(File.Exists(Path.Combine(rootPath, "temp", key + ".tmp")));
        }
        finally
        {
            Directory.Delete(rootPath, recursive: true);
        }
    }

    [Fact]
    public async Task ClamAvScanner_TimeoutReturnsFailClosedError()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var rootPath = CreateTempDirectory();
        try
        {
            var scriptPath = Path.Combine(rootPath, "slow-clam.sh");
            await File.WriteAllTextAsync(scriptPath, "#!/bin/sh\nsleep 10\nexit 0\n");
            File.SetUnixFileMode(
                scriptPath,
                UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

            var samplePath = Path.Combine(rootPath, "sample.bin");
            await File.WriteAllBytesAsync(samplePath, [1, 2, 3, 4]);

            var scanner = new ClamAvScanner(
                Options.Create(new ClamAvScannerOptions
                {
                    ExecutablePath = scriptPath,
                    TimeoutSeconds = 1
                }),
                NullLogger<ClamAvScanner>.Instance);

            var result = await scanner.ScanAsync(samplePath);

            Assert.Equal(MalwareScanStatus.Error, result.Status);
            Assert.NotNull(result.Detail);
            Assert.Contains("timed out", result.Detail!, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            Directory.Delete(rootPath, recursive: true);
        }
    }

    private static LocalFileStorage CreateStorage(string rootPath)
    {
        return new LocalFileStorage(
            Options.Create(new LocalFileStorageOptions
            {
                RootPath = rootPath
            }));
    }

    private static string CreateTempDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), $"meldeplattform-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return path;
    }
}
