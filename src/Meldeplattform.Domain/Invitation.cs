namespace Meldeplattform.Domain;

public sealed class Invitation
{
    public Guid Id { get; private init; } = Guid.NewGuid();
    public Guid UserId { get; private init; }
    public byte[] TokenHash { get; private init; } = [];
    public DateTimeOffset CreatedAtUtc { get; private init; }
    public DateTimeOffset ExpiresAtUtc { get; private init; }
    public DateTimeOffset? UsedAtUtc { get; private set; }
    public Guid IssuerUserId { get; private init; }
    public bool Revoked { get; private set; }
    public ICollection<InvitationGroupSelection> GroupSelections { get; private init; } = new List<InvitationGroupSelection>();
    public ICollection<InvitationSurveySelection> SurveySelections { get; private init; } = new List<InvitationSurveySelection>();

    private Invitation()
    {
    }

    public Invitation(
        Guid userId,
        byte[] tokenHash,
        Guid issuerUserId,
        DateTimeOffset createdAtUtc,
        DateTimeOffset expiresAtUtc,
        IReadOnlyCollection<Guid> reporterGroupIds,
        IReadOnlyCollection<Guid>? openSurveyIds = null)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(userId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(issuerUserId, Guid.Empty);
        if (tokenHash.Length != 32)
        {
            throw new ArgumentException("Invitation token hashes must contain 32 bytes.", nameof(tokenHash));
        }
        if (expiresAtUtc <= createdAtUtc)
        {
            throw new ArgumentException("Invitation expiry must follow creation.", nameof(expiresAtUtc));
        }
        if (reporterGroupIds.Count == 0)
        {
            throw new ArgumentException("An invitation requires at least one reporter group.", nameof(reporterGroupIds));
        }
        if (reporterGroupIds.Any(groupId => groupId == Guid.Empty))
        {
            throw new ArgumentException("Invitation group IDs must be valid.", nameof(reporterGroupIds));
        }
        if (reporterGroupIds.Distinct().Count() != reporterGroupIds.Count)
        {
            throw new ArgumentException("Invitation groups must be unique.", nameof(reporterGroupIds));
        }
        if (openSurveyIds?.Any(surveyId => surveyId == Guid.Empty) == true)
        {
            throw new ArgumentException("Invitation survey IDs must be valid.", nameof(openSurveyIds));
        }
        if (openSurveyIds is not null &&
            openSurveyIds.Distinct().Count() != openSurveyIds.Count)
        {
            throw new ArgumentException("Invitation surveys must be unique.", nameof(openSurveyIds));
        }

        UserId = userId;
        TokenHash = tokenHash;
        IssuerUserId = issuerUserId;
        CreatedAtUtc = createdAtUtc.ToUniversalTime();
        ExpiresAtUtc = expiresAtUtc.ToUniversalTime();
        GroupSelections = reporterGroupIds
            .Select(groupId => new InvitationGroupSelection(Id, groupId))
            .ToList();
        SurveySelections = (openSurveyIds ?? [])
            .Select(surveyId => new InvitationSurveySelection(Id, surveyId))
            .ToList();
    }

    public bool IsActive(DateTimeOffset nowUtc)
    {
        return !Revoked &&
               UsedAtUtc is null &&
               ExpiresAtUtc > nowUtc.ToUniversalTime();
    }

    public void MarkUsed(DateTimeOffset usedAtUtc)
    {
        var nowUtc = usedAtUtc.ToUniversalTime();
        if (!IsActive(nowUtc))
        {
            throw new InvalidOperationException("The invitation is no longer active.");
        }

        UsedAtUtc = nowUtc;
    }

    public void Revoke(DateTimeOffset revokedAtUtc)
    {
        if (Revoked)
        {
            return;
        }

        Revoked = true;
    }
}
