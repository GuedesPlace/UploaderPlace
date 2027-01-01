using Meldeplattform.Application.Audit;
using Meldeplattform.Domain;
using Meldeplattform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Meldeplattform.Infrastructure.Audit;

public sealed class AuditEventQuery(ApplicationDbContext dbContext) : IAuditEventQuery
{
    public async Task<AuditPage> QueryAsync(
        AuditFilter filter,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 10, 100);

        var query = ApplyFilter(dbContext.AuditEvents.AsNoTracking(), filter);
        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(item => item.OccurredAtUtc)
            .ThenByDescending(item => item.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new AuditPage(items, totalCount, page, pageSize);
    }

    public async Task<AuditExportPage> ExportAsync(
        AuditFilter filter,
        int maxEntries,
        CancellationToken cancellationToken = default)
    {
        var boundedMaxEntries = Math.Clamp(maxEntries, 1, AuditExportDefaults.MaxEntries);
        var items = await ApplyFilter(dbContext.AuditEvents.AsNoTracking(), filter)
            .OrderByDescending(item => item.OccurredAtUtc)
            .ThenByDescending(item => item.Id)
            .Take(boundedMaxEntries + 1)
            .ToListAsync(cancellationToken);

        var isTruncated = items.Count > boundedMaxEntries;
        if (isTruncated)
        {
            items.RemoveAt(items.Count - 1);
        }

        return new AuditExportPage(items, boundedMaxEntries, isTruncated);
    }

    private static IQueryable<AuditEvent> ApplyFilter(
        IQueryable<AuditEvent> query,
        AuditFilter filter)
    {
        if (filter.FromUtc is not null)
        {
            query = query.Where(item => item.OccurredAtUtc >= filter.FromUtc.Value);
        }
        if (filter.ToUtc is not null)
        {
            query = query.Where(item => item.OccurredAtUtc <= filter.ToUtc.Value);
        }
        if (!string.IsNullOrWhiteSpace(filter.Action))
        {
            query = query.Where(item => item.Action == filter.Action.Trim());
        }
        if (!string.IsNullOrWhiteSpace(filter.ResourceType))
        {
            query = query.Where(item => item.ResourceType == filter.ResourceType.Trim());
        }
        if (!string.IsNullOrWhiteSpace(filter.ResourceId))
        {
            query = query.Where(item => item.ResourceId == filter.ResourceId.Trim());
        }
        if (!string.IsNullOrWhiteSpace(filter.Outcome))
        {
            query = query.Where(item => item.Outcome == filter.Outcome.Trim());
        }

        return query;
    }
}
