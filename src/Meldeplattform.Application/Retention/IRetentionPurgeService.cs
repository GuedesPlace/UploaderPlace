namespace Meldeplattform.Application.Retention;

public sealed record RetentionPurgeResult(
    int ReportsClaimed,
    int ReportsPurged,
    int FilesDeleted,
    int Failures);

public interface IRetentionPurgeService
{
    Task<RetentionPurgeResult> PurgeExpiredAsync(
        int batchSize = 100,
        CancellationToken cancellationToken = default);
}
