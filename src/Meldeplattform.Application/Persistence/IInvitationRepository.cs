using Meldeplattform.Domain;

namespace Meldeplattform.Application.Persistence;

public interface IInvitationRepository
{
    Task<Invitation?> FindActiveAsync(
        Guid invitationId,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default);

    void Add(Invitation invitation);
}
