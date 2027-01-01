using System.Data;
using Meldeplattform.Application.Files;
using Meldeplattform.Application.Retention;
using Meldeplattform.Domain;
using Meldeplattform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Meldeplattform.Infrastructure.Retention;

public sealed class RetentionPurgeService(
    ApplicationDbContext dbContext,
    IFileStorage fileStorage,
    ILogger<RetentionPurgeService> logger) : IRetentionPurgeService
{
    public async Task<RetentionPurgeResult> PurgeExpiredAsync(
        int batchSize = 100,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(batchSize);

        var now = DateTimeOffset.UtcNow;
        var reports = await dbContext.Reports
            .Include(report => report.Files)
            .Where(report =>
                (report.ExpiresAtUtc != null && report.ExpiresAtUtc <= now) ||
                report.Status == ReportStatus.Expired)
            .OrderBy(report => report.ExpiresAtUtc)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

        var reportsPurged = 0;
        var filesDeleted = 0;
        var failures = 0;

        foreach (var report in reports)
        {
            try
            {
                await PurgeReportAsync(report, now, cancellationToken);
                reportsPurged++;
                filesDeleted += report.Files.Count;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception exception)
            {
                failures++;
                logger.LogError(
                    "Retention purge failed for report {ReportId}. Error type: {ErrorType}.",
                    report.Id,
                    exception.GetType().Name);
            }
        }

        return new RetentionPurgeResult(
            reports.Count,
            reportsPurged,
            filesDeleted,
            failures);
    }

    private async Task PurgeReportAsync(
        Report report,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        var current = await dbContext.Reports
            .Include(item => item.Files)
            .SingleAsync(item => item.Id == report.Id, cancellationToken);

        current.MarkExpired(now);
        foreach (var file in current.Files)
        {
            file.MarkPendingDelete(now);
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        foreach (var file in current.Files.ToArray())
        {
            await fileStorage.DeleteAsync(file.StorageKey, cancellationToken);
            file.MarkDeleted();
        }

        dbContext.UploadedFiles.RemoveRange(current.Files);
        dbContext.Reports.Remove(current);
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
