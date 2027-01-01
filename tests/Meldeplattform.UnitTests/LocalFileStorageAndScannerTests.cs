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
    public async Task DeleteAsync_RemovesExistingFileAndReturnsDeleted()
    {
        var rootPath = CreateTempDirectory();
        try
        {
            var storage = CreateStorage(rootPath);
            var key = Guid.NewGuid().ToString("N");
            await storage.WriteToQuarantineAsync(new MemoryStream([1, 2, 3]), key);
            await storage.MoveToActiveAsync(key);

            var outcome = await storage.TryDeleteAsync(key);

            Assert.Equal(FileDeletionOutcome.Deleted, outcome);
            Assert.False(File.Exists(Path.Combine(rootPath, "active", key + ".bin")));
        }
        finally
        {
            Directory.Delete(rootPath, recursive: true);
        }
    }

    [Fact]
    public async Task DeleteAsync_MissingFileReturnsMissing()
    {
        var rootPath = CreateTempDirectory();
        try
        {
            var storage = CreateStorage(rootPath);
            var outcome = await storage.TryDeleteAsync(Guid.NewGuid().ToString("N"));

            Assert.Equal(FileDeletionOutcome.Missing, outcome);
        }
        finally
        {
            Directory.Delete(rootPath, recursive: true);
        }
    }

    [Fact]
    public async Task DeleteAsync_RejectsTraversalStorageKey()
    {
        var rootPath = CreateTempDirectory();
        try
        {
            var storage = CreateStorage(rootPath);

            await Assert.ThrowsAsync<ArgumentException>(() =>
                storage.TryDeleteAsync("../outside"));
        }
        finally
        {
            Directory.Delete(rootPath, recursive: true);
        }
    }

    [Fact]
    public async Task DeleteAsync_DeletesSymlinkInsideStorageRoot()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var rootPath = CreateTempDirectory();
        try
        {
            var storage = CreateStorage(rootPath);
            var key = Guid.NewGuid().ToString("N");
            var targetPath = Path.Combine(rootPath, "active", "retained.bin");
            var linkPath = Path.Combine(rootPath, "active", key + ".bin");
            await File.WriteAllBytesAsync(targetPath, [1, 2, 3]);
            File.CreateSymbolicLink(linkPath, targetPath);

            var outcome = await storage.TryDeleteAsync(key);

            Assert.Equal(FileDeletionOutcome.Deleted, outcome);
            Assert.False(File.Exists(linkPath));
            Assert.True(File.Exists(targetPath));
        }
        finally
        {
            Directory.Delete(rootPath, recursive: true);
        }
    }

    [Fact]
    public async Task DeleteAsync_RejectsSymlinkOutsideStorageRoot()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var rootPath = CreateTempDirectory();
        var outsidePath = Path.Combine(Path.GetTempPath(), $"meldeplattform-outside-{Guid.NewGuid():N}.bin");
        try
        {
            var storage = CreateStorage(rootPath);
            var key = Guid.NewGuid().ToString("N");
            var linkPath = Path.Combine(rootPath, "active", key + ".bin");
            await File.WriteAllBytesAsync(outsidePath, [1, 2, 3]);
            File.CreateSymbolicLink(linkPath, outsidePath);

            await Assert.ThrowsAsync<IOException>(() => storage.TryDeleteAsync(key));
            Assert.True(File.Exists(outsidePath));
        }
        finally
        {
            if (File.Exists(outsidePath))
            {
                File.Delete(outsidePath);
            }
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
