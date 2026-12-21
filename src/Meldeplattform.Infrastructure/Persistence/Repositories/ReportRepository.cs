using Meldeplattform.Application.Persistence;
using Meldeplattform.Domain;
using Microsoft.EntityFrameworkCore;

namespace Meldeplattform.Infrastructure.Persistence.Repositories;

public sealed class ReportRepository : IReportRepository
{
    private readonly ApplicationDbContext _dbContext;

    public ReportRepository(ApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<Report?> FindOwnedAsync(
        Guid reportId,
        Guid ownerUserId,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.Reports
            .AsNoTracking()
            .Where(report =>
                report.Id == reportId
                && report.OwnerUserId == ownerUserId
                && (report.ExpiresAtUtc == null || report.ExpiresAtUtc > nowUtc)
                && report.Status != ReportStatus.Expired)
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Report>> ListOwnedAsync(
        Guid ownerUserId,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.Reports
            .AsNoTracking()
            .Where(report =>
                report.OwnerUserId == ownerUserId
                && (report.ExpiresAtUtc == null || report.ExpiresAtUtc > nowUtc)
                && report.Status != ReportStatus.Expired)
            .ToListAsync(cancellationToken);
    }

    public void Add(Report report)
    {
        _dbContext.Reports.Add(report);
    }
}
