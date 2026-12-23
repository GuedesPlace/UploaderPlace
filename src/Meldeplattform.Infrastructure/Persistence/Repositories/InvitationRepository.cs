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

    public Task<Invitation?> FindByIdAsync(
        Guid invitationId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.Invitations
            .Include(invitation => invitation.GroupSelections)
            .Include(invitation => invitation.SurveySelections)
            .SingleOrDefaultAsync(
                invitation => invitation.Id == invitationId,
                cancellationToken);
    }

    public async Task RevokeAsync(
        Guid invitationId,
        DateTimeOffset revokedAtUtc,
        CancellationToken cancellationToken = default)
    {
        var invitation = await _dbContext.Invitations
            .SingleOrDefaultAsync(
                item => item.Id == invitationId,
                cancellationToken);
        if (invitation is null)
        {
            return;
        }

        invitation.Revoke(revokedAtUtc);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }
}
