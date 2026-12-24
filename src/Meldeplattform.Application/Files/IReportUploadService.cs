namespace Meldeplattform.Application.Files;

public interface IReportUploadService
{
    Task<ReportUploadResult> UploadAsync(
        Guid ownerUserId,
        Guid surveyId,
        string description,
        IReadOnlyCollection<ReportUploadFile> files,
        CancellationToken cancellationToken = default);
}
