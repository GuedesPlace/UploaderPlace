namespace Meldeplattform.Application.Files;

public sealed record ReportUploadFile(
    string OriginalName,
    string? CandidateMediaType,
    long Length,
    Stream Content);
