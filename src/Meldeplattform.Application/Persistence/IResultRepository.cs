using Meldeplattform.Domain;

namespace Meldeplattform.Application.Persistence;

public interface IResultRepository
{
    Task<Result?> FindPublishedForRecipientAsync(
        Guid resultId,
        Guid recipientUserId,
        CancellationToken cancellationToken = default);

    void Add(Result result);
}
