namespace Meldeplattform.Application.Files;

public enum FileDeletionOutcome
{
    Deleted,
    Missing
}

public interface IFileStorage
{
    Task<QuarantinedFile> WriteToQuarantineAsync(
        Stream content,
        string storageKey,
        CancellationToken cancellationToken = default);

    Task MoveToActiveAsync(string storageKey, CancellationToken cancellationToken = default);

    Task DeleteAsync(string storageKey, CancellationToken cancellationToken = default);

    Task<FileDeletionOutcome> TryDeleteAsync(
        string storageKey,
        CancellationToken cancellationToken = default);

    Task DeleteQuarantineArtifactsAsync(
        string storageKey,
        CancellationToken cancellationToken = default);

    Task<Stream?> OpenActiveAsync(
        string storageKey,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<string>> ListExpiredQuarantineKeysAsync(
        DateTimeOffset olderThanUtc,
        CancellationToken cancellationToken = default);
}
