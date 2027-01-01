using Meldeplattform.Domain;

namespace Meldeplattform.Application.Audit;

public sealed record AuditFilter(
    DateTimeOffset? FromUtc,
    DateTimeOffset? ToUtc,
    string? Action,
    string? ResourceType,
    string? Outcome,
    string? ResourceId);

public sealed record AuditPage(
    IReadOnlyCollection<AuditEvent> Items,
    int TotalCount,
    int Page,
    int PageSize);

public interface IAuditEventQuery
{
    Task<AuditPage> QueryAsync(
        AuditFilter filter,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyCollection<AuditEvent>> ExportAsync(
        AuditFilter filter,
        CancellationToken cancellationToken = default);
}
