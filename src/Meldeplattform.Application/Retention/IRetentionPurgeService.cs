namespace Meldeplattform.Application.Retention;

public sealed record RetentionPurgeResult(
    int ReportsClaimed,
    int ReportsPurged,
    int FilesDeleted,
    int Failures,
    int MissingFiles = 0,
    int RetryCount = 0);

public interface IRetentionPurgeService
{
    Task<RetentionPurgeResult> PurgeExpiredAsync(
        int batchSize = 100,
        CancellationToken cancellationToken = default);
}
