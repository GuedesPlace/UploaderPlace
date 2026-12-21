namespace Meldeplattform.Domain;

public sealed class ResultRecipient
{
    public Guid ResultId { get; private init; }
    public Guid UserId { get; private init; }
    public DateTimeOffset AssignedAtUtc { get; private init; }
    public Result? Result { get; private init; }

    private ResultRecipient()
    {
    }

    public ResultRecipient(Guid resultId, Guid userId, DateTimeOffset assignedAtUtc)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(resultId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(userId, Guid.Empty);

        ResultId = resultId;
        UserId = userId;
        AssignedAtUtc = assignedAtUtc.ToUniversalTime();
    }
}
