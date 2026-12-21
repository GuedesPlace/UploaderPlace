namespace Meldeplattform.Domain;

public sealed class AuditEvent
{
    public Guid Id { get; private init; } = Guid.NewGuid();
    public DateTimeOffset OccurredAtUtc { get; private init; }
    public Guid? ActorUserId { get; private init; }
    public string Action { get; private init; } = string.Empty;
    public string ResourceType { get; private init; } = string.Empty;
    public string? ResourceId { get; private init; }
    public string Outcome { get; private init; } = string.Empty;
    public Guid CorrelationId { get; private init; }
    public string? RedactedContextJson { get; private init; }

    private AuditEvent()
    {
    }

    public AuditEvent(
        DateTimeOffset occurredAtUtc,
        Guid? actorUserId,
        string action,
        string resourceType,
        string? resourceId,
        string outcome,
        Guid correlationId,
        string? redactedContextJson)
    {
        if (string.IsNullOrWhiteSpace(action))
        {
            throw new ArgumentException("An audit action is required.", nameof(action));
        }
        if (string.IsNullOrWhiteSpace(resourceType))
        {
            throw new ArgumentException("A resource type is required.", nameof(resourceType));
        }
        if (string.IsNullOrWhiteSpace(outcome))
        {
            throw new ArgumentException("An audit outcome is required.", nameof(outcome));
        }

        OccurredAtUtc = occurredAtUtc.ToUniversalTime();
        ActorUserId = actorUserId;
        Action = action.Trim();
        ResourceType = resourceType.Trim();
        ResourceId = resourceId;
        Outcome = outcome.Trim();
        CorrelationId = correlationId;
        RedactedContextJson = redactedContextJson;
    }
}
