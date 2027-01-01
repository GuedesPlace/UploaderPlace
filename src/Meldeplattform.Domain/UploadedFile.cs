namespace Meldeplattform.Domain;

public sealed class UploadedFile
{
    public Guid Id { get; private init; } = Guid.NewGuid();
    public Guid ReportId { get; private init; }
    public Report? Report { get; private init; }
    public string OriginalName { get; private init; } = string.Empty;
    public string StorageKey { get; private init; } = string.Empty;
    public long Length { get; private init; }
    public string? CandidateMediaType { get; private init; }
    public string? ValidatedMediaType { get; private set; }
    public string? ContentHashSha256 { get; private set; }
    public FileStorageStatus StorageStatus { get; private set; } = FileStorageStatus.PendingQuarantine;
    public DateTimeOffset UploadedAtUtc { get; private init; }
    public DateTimeOffset? DeletedAtUtc { get; private set; }
    public DateTimeOffset? ScanCompletedAtUtc { get; private set; }

    private UploadedFile()
    {
    }

    public UploadedFile(
        Guid reportId,
        string originalName,
        string storageKey,
        long length,
        string? candidateMediaType,
        DateTimeOffset uploadedAtUtc)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(reportId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(length);
        if (string.IsNullOrWhiteSpace(originalName))
        {
            throw new ArgumentException("An original file name is required.", nameof(originalName));
        }
        if (string.IsNullOrWhiteSpace(storageKey))
        {
            throw new ArgumentException("A storage key is required.", nameof(storageKey));
        }

        ReportId = reportId;
        OriginalName = originalName.Trim();
        StorageKey = storageKey.Trim();
        Length = length;
        CandidateMediaType = candidateMediaType?.Trim();
        UploadedAtUtc = uploadedAtUtc.ToUniversalTime();
    }

    public void MarkQuarantined()
    {
        if (StorageStatus != FileStorageStatus.PendingQuarantine)
        {
            throw new InvalidOperationException("Only pending files can enter quarantine.");
        }

        StorageStatus = FileStorageStatus.Quarantined;
    }

    public void MarkStored(string validatedMediaType, string contentHashSha256, DateTimeOffset scannedAtUtc)
    {
        if (StorageStatus != FileStorageStatus.Quarantined)
        {
            throw new InvalidOperationException("Only quarantined files can be activated.");
        }
        if (string.IsNullOrWhiteSpace(validatedMediaType))
        {
            throw new ArgumentException("A validated media type is required.", nameof(validatedMediaType));
        }
        if (contentHashSha256.Length != 64 ||
            contentHashSha256.Any(character => !Uri.IsHexDigit(character)))
        {
            throw new ArgumentException("A SHA-256 hex hash is required.", nameof(contentHashSha256));
        }

        ValidatedMediaType = validatedMediaType.Trim();
        ContentHashSha256 = contentHashSha256.ToLowerInvariant();
        ScanCompletedAtUtc = scannedAtUtc.ToUniversalTime();
        StorageStatus = FileStorageStatus.Stored;
    }

    public void MarkRejected(DateTimeOffset scannedAtUtc)
    {
        if (StorageStatus is FileStorageStatus.Stored or FileStorageStatus.Deleted)
        {
            throw new InvalidOperationException("Stored or deleted files cannot be rejected.");
        }

        ScanCompletedAtUtc = scannedAtUtc.ToUniversalTime();
        StorageStatus = FileStorageStatus.Rejected;
    }

    public void MarkPendingDelete(DateTimeOffset deletedAtUtc)
    {
        if (StorageStatus is FileStorageStatus.PendingDelete or FileStorageStatus.Deleted)
        {
            return;
        }

        DeletedAtUtc = deletedAtUtc.ToUniversalTime();
        StorageStatus = FileStorageStatus.PendingDelete;
    }

    public void MarkDeleted()
    {
        StorageStatus = FileStorageStatus.Deleted;
    }
}
