using Meldeplattform.Application.Files;
using Microsoft.Extensions.Options;
using System.Text.RegularExpressions;

namespace Meldeplattform.Infrastructure.Files;

public sealed class LocalFileStorage : IFileStorage
{
    private static readonly Regex StorageKeyRegex = new(
        "^[a-f0-9]{32}$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private readonly string _rootPath;
    private readonly string _tempPath;
    private readonly string _quarantinePath;
    private readonly string _activePath;

    public LocalFileStorage(IOptions<LocalFileStorageOptions> options)
    {
        _rootPath = Path.GetFullPath(options.Value.RootPath);
        _tempPath = Path.Combine(_rootPath, "temp");
        _quarantinePath = Path.Combine(_rootPath, "quarantine");
        _activePath = Path.Combine(_rootPath, "active");

        if (Directory.Exists(_rootPath))
        {
            EnsureDirectoryNotSymlink(_rootPath);
        }
        Directory.CreateDirectory(_tempPath);
        Directory.CreateDirectory(_quarantinePath);
        Directory.CreateDirectory(_activePath);
        EnsureDirectoryNotSymlink(_tempPath);
        EnsureDirectoryNotSymlink(_quarantinePath);
        EnsureDirectoryNotSymlink(_activePath);
        RestrictDirectoryPermissions(_tempPath);
        RestrictDirectoryPermissions(_quarantinePath);
        RestrictDirectoryPermissions(_activePath);
    }

    public async Task<QuarantinedFile> WriteToQuarantineAsync(
        Stream content,
        string storageKey,
        CancellationToken cancellationToken = default)
    {
        ValidateStorageKey(storageKey);
        var tempPath = GetTempPath(storageKey);
        var quarantinePath = GetQuarantinePath(storageKey);
        await using var output = new FileStream(
            tempPath,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 64 * 1024,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        await content.CopyToAsync(output, cancellationToken);
        await output.FlushAsync(cancellationToken);
        RestrictFilePermissions(tempPath);

        try
        {
            File.Move(tempPath, quarantinePath);
            RestrictFilePermissions(quarantinePath);
        }
        catch
        {
            DeleteIfPresent(tempPath);
            throw;
        }

        var length = new FileInfo(quarantinePath).Length;
        return new QuarantinedFile(storageKey, quarantinePath, length);
    }

    public Task MoveToActiveAsync(string storageKey, CancellationToken cancellationToken = default)
    {
        ValidateStorageKey(storageKey);
        var quarantinePath = GetQuarantinePath(storageKey);
        var activePath = GetActivePath(storageKey);
        if (!File.Exists(quarantinePath))
        {
            throw new FileNotFoundException(
                "The quarantined file is not available for activation.",
                storageKey);
        }

        if (File.Exists(activePath))
        {
            throw new IOException("An active file with the same storage key already exists.");
        }

        File.Move(quarantinePath, activePath, overwrite: false);
        RestrictFilePermissions(activePath);
        return Task.CompletedTask;
    }

    public async Task DeleteAsync(string storageKey, CancellationToken cancellationToken = default)
    {
        await TryDeleteAsync(storageKey, cancellationToken);
    }

    public Task<FileDeletionOutcome> TryDeleteAsync(
        string storageKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ValidateStorageKey(storageKey);

        var deleted = false;
        deleted |= DeleteIfPresent(GetTempPath(storageKey));
        deleted |= DeleteIfPresent(GetQuarantinePath(storageKey));
        deleted |= DeleteIfPresent(GetActivePath(storageKey));

        return Task.FromResult(
            deleted ? FileDeletionOutcome.Deleted : FileDeletionOutcome.Missing);
    }

    public Task DeleteQuarantineArtifactsAsync(
        string storageKey,
        CancellationToken cancellationToken = default)
    {
        ValidateStorageKey(storageKey);
        DeleteIfPresent(GetTempPath(storageKey));
        DeleteIfPresent(GetQuarantinePath(storageKey));
        return Task.CompletedTask;
    }

    public Task<Stream?> OpenActiveAsync(
        string storageKey,
        CancellationToken cancellationToken = default)
    {
        var activePath = GetActivePath(storageKey);
        if (!File.Exists(activePath))
        {
            return Task.FromResult<Stream?>(null);
        }

        Stream stream = new FileStream(
            activePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 64 * 1024,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        return Task.FromResult<Stream?>(stream);
    }

    public Task<IReadOnlyList<string>> ListExpiredQuarantineKeysAsync(
        DateTimeOffset olderThanUtc,
        CancellationToken cancellationToken = default)
    {
        var keys = Directory.EnumerateFiles(_quarantinePath, "*.bin", SearchOption.TopDirectoryOnly)
            .Concat(Directory.EnumerateFiles(_tempPath, "*.tmp", SearchOption.TopDirectoryOnly))
            .Where(path => File.GetLastWriteTimeUtc(path) <= olderThanUtc.UtcDateTime)
            .Select(path => Path.GetFileNameWithoutExtension(path))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        return Task.FromResult<IReadOnlyList<string>>(keys);
    }

    private string GetTempPath(string storageKey) =>
        Path.Combine(_tempPath, storageKey + ".tmp");

    private string GetQuarantinePath(string storageKey) =>
        Path.Combine(_quarantinePath, storageKey + ".bin");

    private string GetActivePath(string storageKey) =>
        Path.Combine(_activePath, storageKey + ".bin");

    private static void RestrictDirectoryPermissions(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        new DirectoryInfo(path).UnixFileMode =
            UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;
    }

    private static void EnsureDirectoryNotSymlink(string path)
    {
        if (!Directory.Exists(path))
        {
            return;
        }

        var attributes = File.GetAttributes(path);
        if ((attributes & FileAttributes.ReparsePoint) != 0)
        {
            throw new IOException("A storage directory may not be a symlink.");
        }
    }

    private static void RestrictFilePermissions(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        File.SetUnixFileMode(
            path,
            UnixFileMode.UserRead | UnixFileMode.UserWrite);
    }

    private bool DeleteIfPresent(string path)
    {
        EnsureTargetWithinStorageRoot(path);

        if (Directory.Exists(path))
        {
            throw new IOException("Storage deletion target is a directory.");
        }

        FileAttributes attributes;
        try
        {
            attributes = File.GetAttributes(path);
        }
        catch (FileNotFoundException)
        {
            return false;
        }
        catch (DirectoryNotFoundException)
        {
            return false;
        }

        if ((attributes & FileAttributes.ReparsePoint) != 0)
        {
            var link = new FileInfo(path);
            var target = link.ResolveLinkTarget(returnFinalTarget: true);
            if (target is null)
            {
                throw new IOException("The storage deletion target is an unresolved symlink.");
            }

            EnsureResolvedTargetWithinStorageRoot(target.FullName);
            File.Delete(path);
            return true;
        }

        if (!File.Exists(path))
        {
            return false;
        }

        File.Delete(path);
        return true;
    }

    private void EnsureTargetWithinStorageRoot(string path)
    {
        var fullPath = Path.GetFullPath(path);
        EnsureResolvedTargetWithinStorageRoot(fullPath);

        var parent = Path.GetDirectoryName(fullPath);
        while (!string.IsNullOrEmpty(parent))
        {
            if (Directory.Exists(parent))
            {
                var attributes = File.GetAttributes(parent);
                if ((attributes & FileAttributes.ReparsePoint) != 0)
                {
                    throw new IOException("A storage directory component is a symlink.");
                }
            }

            if (Path.GetFullPath(parent).Equals(_rootPath, StringComparison.Ordinal))
            {
                break;
            }

            var next = Path.GetDirectoryName(parent);
            if (next is null || next.Equals(parent, StringComparison.Ordinal))
            {
                break;
            }
            parent = next;
        }
    }

    private void EnsureResolvedTargetWithinStorageRoot(string resolvedPath)
    {
        var fullRoot = _rootPath.EndsWith(Path.DirectorySeparatorChar)
            ? _rootPath
            : _rootPath + Path.DirectorySeparatorChar;
        var fullPath = Path.GetFullPath(resolvedPath);
        var relative = Path.GetRelativePath(_rootPath, fullPath);

        if (relative == ".." ||
            relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) ||
            Path.IsPathRooted(relative))
        {
            throw new IOException("Storage deletion target resolves outside the storage root.");
        }

        if (!fullPath.StartsWith(fullRoot, StringComparison.Ordinal))
        {
            throw new IOException("Storage deletion target is outside the storage root.");
        }
    }

    private static void ValidateStorageKey(string storageKey)
    {
        if (!StorageKeyRegex.IsMatch(storageKey))
        {
            throw new ArgumentException("The storage key has an invalid format.", nameof(storageKey));
        }
    }
}
