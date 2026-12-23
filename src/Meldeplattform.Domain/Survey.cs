namespace Meldeplattform.Domain;

public sealed class Survey
{
    public Guid Id { get; private init; } = Guid.NewGuid();
    public Guid ReporterGroupId { get; private init; }
    public string Title { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public SurveyStatus Status { get; private set; } = SurveyStatus.Open;
    public DateTimeOffset CreatedAtUtc { get; private init; }
    public DateTimeOffset? ClosedAtUtc { get; private set; }
    public Guid CreatedByUserId { get; private init; }
    public uint RowVersion { get; private set; }
    public ICollection<SurveyParticipant> Participants { get; private init; } = new List<SurveyParticipant>();
    public ICollection<Report> Reports { get; private init; } = new List<Report>();
    public ICollection<Result> Results { get; private init; } = new List<Result>();

    private Survey()
    {
    }

    public Survey(
        Guid reporterGroupId,
        Guid createdByUserId,
        string title,
        string? description,
        DateTimeOffset createdAtUtc,
        IReadOnlyCollection<Guid> activeMemberUserIds)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(reporterGroupId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(createdByUserId, Guid.Empty);
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new ArgumentException("A survey title is required.", nameof(title));
        }

        var uniqueMemberIds = activeMemberUserIds
            .Distinct()
            .ToArray();
        if (uniqueMemberIds.Any(userId => userId == Guid.Empty))
        {
            throw new ArgumentException("Survey participant IDs must be valid.", nameof(activeMemberUserIds));
        }

        ReporterGroupId = reporterGroupId;
        CreatedByUserId = createdByUserId;
        Title = title.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        CreatedAtUtc = createdAtUtc.ToUniversalTime();
        Participants = uniqueMemberIds
            .Select(userId => new SurveyParticipant(Id, userId, CreatedAtUtc, "SurveyCreated"))
            .ToList();
    }

    public void Close(DateTimeOffset nowUtc)
    {
        if (Status == SurveyStatus.Closed)
        {
            return;
        }

        Status = SurveyStatus.Closed;
        ClosedAtUtc = nowUtc.ToUniversalTime();
    }
}
