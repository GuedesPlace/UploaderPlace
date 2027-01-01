using System.Data;
using Meldeplattform.Application.Files;
using Meldeplattform.Application.Retention;
using Meldeplattform.Domain;
using Meldeplattform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Meldeplattform.Application.Audit;

namespace Meldeplattform.Infrastructure.Retention;

public sealed class RetentionPurgeService(
    ApplicationDbContext dbContext,
    IFileStorage fileStorage,
    ILogger<RetentionPurgeService> logger,
    IAuditRecorder auditRecorder) : IRetentionPurgeService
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
        var missingFiles = 0;
        var retryCount = 0;

        foreach (var report in reports)
        {
            try
            {
                var attempt = await PurgeReportAsync(report, now, cancellationToken);
                filesDeleted += attempt.FilesDeleted;
                missingFiles += attempt.MissingFiles;
                failures += attempt.Failures;
                retryCount += attempt.RetryCount;
                if (attempt.Succeeded)
                {
                    reportsPurged++;
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception exception)
            {
                failures++;
                logger.LogError(
                    "Retention purge report attempt failed for report {ReportId}. Error type: {ErrorType}.",
                    report.Id,
                    exception.GetType().Name);
                retryCount++;
            }
        }

        var result = new RetentionPurgeResult(
            reports.Count,
            reportsPurged,
            filesDeleted,
            failures,
            missingFiles,
            retryCount);
        await auditRecorder.RecordAsync(
            new AuditRecord(
                null,
                AuditActions.RetentionPurged,
                "Retention",
                null,
                failures == 0 ? "Succeeded" : "PartiallySucceeded",
                new Dictionary<string, string?>
                {
                    ["purged_count"] = reportsPurged.ToString(),
                    ["retry_count"] = retryCount.ToString()
                }),
            cancellationToken);
        return result;
    }

    private sealed record PurgeAttempt(
        bool Succeeded,
        int FilesDeleted,
        int MissingFiles,
        int Failures,
        int RetryCount);

    private async Task<PurgeAttempt> PurgeReportAsync(
        Report report,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await using var pendingTransaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"""SELECT "id" FROM "surveys" WHERE "id" = {report.SurveyId} FOR UPDATE""",
            cancellationToken);
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"""SELECT "id" FROM "reports" WHERE "id" = {report.Id} FOR UPDATE""",
            cancellationToken);

        var current = await dbContext.Reports
            .Include(item => item.Files)
            .SingleOrDefaultAsync(item => item.Id == report.Id, cancellationToken);
        if (current is null)
        {
            await pendingTransaction.CommitAsync(cancellationToken);
            return new PurgeAttempt(true, 0, 0, 0, 0);
        }

        try
        {
            current.MarkExpired(now);
            foreach (var file in current.Files)
            {
                file.MarkPendingDelete(now);
            }
            await dbContext.SaveChangesAsync(cancellationToken);
            await pendingTransaction.CommitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            await pendingTransaction.RollbackAsync(cancellationToken);
            logger.LogError(
                "Retention purge could not persist PendingDelete for report {ReportId}. Error type: {ErrorType}.",
                report.Id,
                exception.GetType().Name);
            return new PurgeAttempt(false, 0, 0, 1, 1);
        }

        var filesDeleted = 0;
        var missingFiles = 0;
        var fileFailures = 0;
        var retryCount = 0;
        var deletableFiles = new List<UploadedFile>();

        foreach (var file in current.Files.ToArray())
        {
            try
            {
                var outcome = await fileStorage.TryDeleteAsync(file.StorageKey, cancellationToken);
                deletableFiles.Add(file);
                if (outcome == FileDeletionOutcome.Deleted)
                {
                    filesDeleted++;
                }
                else
                {
                    missingFiles++;
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception exception)
            {
                fileFailures++;
                retryCount++;
                logger.LogError(
                    "Retention purge file deletion failed for report {ReportId}, file {FileId}. StorageStatus: {StorageStatus}. Error type: {ErrorType}.",
                    report.Id,
                    file.Id,
                    file.StorageStatus,
                    exception.GetType().Name);
            }
        }

        await using var metadataTransaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        try
        {
            var metadata = await dbContext.Reports
                .Include(item => item.Files)
                .SingleOrDefaultAsync(item => item.Id == report.Id, cancellationToken);
            if (metadata is null)
            {
                await metadataTransaction.CommitAsync(cancellationToken);
                return new PurgeAttempt(true, filesDeleted, missingFiles, 0, retryCount);
            }

            foreach (var file in deletableFiles)
            {
                var metadataFile = metadata.Files.Single(item => item.Id == file.Id);
                metadataFile.MarkDeleted();
            }

            await dbContext.SaveChangesAsync(cancellationToken);

            if (fileFailures > 0)
            {
                await metadataTransaction.CommitAsync(cancellationToken);
                return new PurgeAttempt(
                    false,
                    filesDeleted,
                    missingFiles,
                    fileFailures,
                    retryCount);
            }

            dbContext.UploadedFiles.RemoveRange(metadata.Files);
            dbContext.Reports.Remove(metadata);
            await dbContext.SaveChangesAsync(cancellationToken);
            await metadataTransaction.CommitAsync(cancellationToken);
            return new PurgeAttempt(
                true,
                filesDeleted,
                missingFiles,
                0,
                retryCount);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            await metadataTransaction.RollbackAsync(cancellationToken);
            logger.LogError(
                "Retention purge could not finalize report metadata for report {ReportId}. Error type: {ErrorType}.",
                report.Id,
                exception.GetType().Name);
            return new PurgeAttempt(
                false,
                filesDeleted,
                missingFiles,
                Math.Max(1, fileFailures),
                retryCount + 1);
        }
    }
}
