namespace Meldeplattform.Domain;

public sealed class Report
{
    public Guid Id { get; private init; } = Guid.NewGuid();
    public Guid SurveyId { get; private init; }
    public Guid OwnerUserId { get; private init; }
    public DateTimeOffset CreatedAtUtc { get; private init; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }
    public DateTimeOffset? ExpiresAtUtc { get; private set; }
    public ReportStatus Status { get; private set; } = ReportStatus.Created;
    public string Description { get; private set; } = string.Empty;
    public string? ProcessingReason { get; private set; }
    public uint RowVersion { get; private set; }
    public ICollection<UploadedFile> Files { get; private init; } = new List<UploadedFile>();

    private Report()
    {
    }

    public Report(Guid surveyId, Guid ownerUserId, string description, DateTimeOffset createdAtUtc)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(surveyId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(ownerUserId, Guid.Empty);

        SurveyId = surveyId;
        OwnerUserId = ownerUserId;
        Description = description.Trim();
        CreatedAtUtc = createdAtUtc.ToUniversalTime();
        UpdatedAtUtc = CreatedAtUtc;
    }

    public void MarkUploaded(DateTimeOffset uploadedAtUtc)
    {
        if (Status != ReportStatus.Created)
        {
            throw new InvalidOperationException("Retention is established only for the first successful upload.");
        }

        var uploadedUtc = uploadedAtUtc.ToUniversalTime();
        ExpiresAtUtc = RetentionPolicy.CalculateExpiresAtUtc(uploadedUtc);
        Status = ReportStatus.Uploaded;
        UpdatedAtUtc = uploadedUtc;
    }

    public void MarkExpired(DateTimeOffset nowUtc)
    {
        if (RetentionPolicy.IsExpired(ExpiresAtUtc, nowUtc))
        {
            Status = ReportStatus.Expired;
            UpdatedAtUtc = nowUtc.ToUniversalTime();
        }
    }
}
