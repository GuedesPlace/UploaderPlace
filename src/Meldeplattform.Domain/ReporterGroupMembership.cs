namespace Meldeplattform.Domain;

public sealed class ReporterGroupMembership
{
    public Guid ReporterGroupId { get; private init; }
    public Guid UserId { get; private init; }
    public DateTimeOffset JoinedAtUtc { get; private init; }
    public DateTimeOffset? LeftAtUtc { get; private set; }

    private ReporterGroupMembership()
    {
    }

    public ReporterGroupMembership(Guid reporterGroupId, Guid userId, DateTimeOffset joinedAtUtc)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(reporterGroupId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(userId, Guid.Empty);
        ReporterGroupId = reporterGroupId;
        UserId = userId;
        JoinedAtUtc = joinedAtUtc.ToUniversalTime();
    }

    public void Leave(DateTimeOffset nowUtc)
    {
        LeftAtUtc = nowUtc.ToUniversalTime();
    }

    public bool IsActive => LeftAtUtc is null;
}
