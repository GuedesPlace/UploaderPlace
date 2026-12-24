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

        Directory.CreateDirectory(_tempPath);
        Directory.CreateDirectory(_quarantinePath);
        Directory.CreateDirectory(_activePath);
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

    public Task DeleteAsync(string storageKey, CancellationToken cancellationToken = default)
    {
        ValidateStorageKey(storageKey);
        DeleteIfPresent(GetTempPath(storageKey));
        DeleteIfPresent(GetQuarantinePath(storageKey));
        DeleteIfPresent(GetActivePath(storageKey));
        return Task.CompletedTask;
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

    private static void DeleteIfPresent(string path)
    {
        if (File.Exists(path))
        {
            File.Delete(path);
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
