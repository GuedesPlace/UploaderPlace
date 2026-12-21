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
    public string? ValidatedMediaType { get; private init; }
    public string? ContentHashSha256 { get; private init; }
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
}
