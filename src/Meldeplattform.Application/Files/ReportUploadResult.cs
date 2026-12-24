namespace Meldeplattform.Application.Files;

public sealed record ReportUploadResult(
    bool Succeeded,
    Guid? ReportId,
    string? Error);
