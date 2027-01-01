namespace Meldeplattform.Application.Audit;

public sealed record AuditRecord(
    Guid? ActorUserId,
    string Action,
    string ResourceType,
    string? ResourceId,
    string Outcome,
    IReadOnlyDictionary<string, string?>? Context = null,
    Guid? CorrelationId = null);
