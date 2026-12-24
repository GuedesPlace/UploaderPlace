using Meldeplattform.Domain;

namespace Meldeplattform.Application.Persistence;

public interface IInvitationRepository
{
    Task<Invitation?> FindActiveAsync(
        Guid invitationId,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default);

    void Add(Invitation invitation);

    Task<Invitation?> FindByIdAsync(
        Guid invitationId,
        CancellationToken cancellationToken = default);

    Task RevokeAsync(
        Guid invitationId,
        DateTimeOffset revokedAtUtc,
        CancellationToken cancellationToken = default);
}
