namespace Meldeplattform.Application.Files;

public sealed record QuarantinedFile(
    string StorageKey,
    string AbsolutePath,
    long Length);
