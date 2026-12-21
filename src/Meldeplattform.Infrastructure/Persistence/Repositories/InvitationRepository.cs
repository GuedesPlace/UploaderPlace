using Meldeplattform.Application.Persistence;
using Meldeplattform.Domain;
using Microsoft.EntityFrameworkCore;

namespace Meldeplattform.Infrastructure.Persistence.Repositories;

public sealed class InvitationRepository : IInvitationRepository
{
    private readonly ApplicationDbContext _dbContext;

    public InvitationRepository(ApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<Invitation?> FindActiveAsync(
        Guid invitationId,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.Invitations
            .AsNoTracking()
            .Where(invitation =>
                invitation.Id == invitationId
                && invitation.UsedAtUtc == null
                && !invitation.Revoked
                && invitation.ExpiresAtUtc > nowUtc)
            .SingleOrDefaultAsync(cancellationToken);
    }

    public void Add(Invitation invitation)
    {
        _dbContext.Invitations.Add(invitation);
    }
}
