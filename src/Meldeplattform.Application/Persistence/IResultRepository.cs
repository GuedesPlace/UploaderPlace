using Meldeplattform.Domain;

namespace Meldeplattform.Application.Persistence;

public interface IResultRepository
{
    Task<Result?> FindByIdAsync(Guid resultId, CancellationToken cancellationToken = default);
    Task<IReadOnlyCollection<Result>> ListForAdminAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyCollection<Result>> ListPublishedForRecipientAsync(
        Guid recipientUserId,
        CancellationToken cancellationToken = default);
    Task<Result?> FindPublishedForRecipientAsync(
        Guid resultId,
        Guid recipientUserId,
        CancellationToken cancellationToken = default);

    void Add(Result result);
}
