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

public sealed record AuditExportPage(
    IReadOnlyCollection<AuditEvent> Items,
    int AppliedLimit,
    bool IsTruncated);

public static class AuditExportDefaults
{
    public const int MaxEntries = 10_000;
}

public interface IAuditEventQuery
{
    Task<AuditPage> QueryAsync(
        AuditFilter filter,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<AuditExportPage> ExportAsync(
        AuditFilter filter,
        int maxEntries,
        CancellationToken cancellationToken = default);
}
