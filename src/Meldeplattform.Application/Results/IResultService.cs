using Meldeplattform.Domain;

namespace Meldeplattform.Application.Results;

public interface IResultService
{
    Task<IReadOnlyCollection<Result>> ListForAdminAsync(
        Guid actorUserId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyCollection<Result>> ListPublishedForReporterAsync(
        Guid reporterUserId,
        CancellationToken cancellationToken = default);

    Task<Result?> FindPublishedForReporterAsync(
        Guid reporterUserId,
        Guid resultId,
        CancellationToken cancellationToken = default);

    Task<ResultOperationResult> CreateAsync(
        Guid actorUserId,
        Guid surveyId,
        string title,
        string content,
        CancellationToken cancellationToken = default);

    Task<ResultOperationResult> UpdateAsync(
        Guid actorUserId,
        Guid resultId,
        string title,
        string content,
        CancellationToken cancellationToken = default);

    Task<ResultOperationResult> MarkReadyAsync(
        Guid actorUserId,
        Guid resultId,
        CancellationToken cancellationToken = default);

    Task<ResultOperationResult> PublishAsync(
        Guid actorUserId,
        Guid resultId,
        CancellationToken cancellationToken = default);

    Task<ResultOperationResult> WithdrawAsync(
        Guid actorUserId,
        Guid resultId,
        string reason,
        CancellationToken cancellationToken = default);
}

public sealed record ResultOperationResult(
    bool Succeeded,
    Guid? ResultId = null,
    string? Error = null);
