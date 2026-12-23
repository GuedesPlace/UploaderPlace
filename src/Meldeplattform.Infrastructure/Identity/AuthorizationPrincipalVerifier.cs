using System.Security.Claims;
using Meldeplattform.Application.Authorization;
using Meldeplattform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Meldeplattform.Infrastructure.Identity;

public sealed class AuthorizationPrincipalVerifier(
    UserManager<ApplicationUser> userManager,
    ApplicationDbContext dbContext)
{
    private readonly SemaphoreSlim accessGate = new(1, 1);

    public async Task<ApplicationUser?> GetActiveUserAsync(
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        await accessGate.WaitAsync(cancellationToken);
        try
        {
            if (principal.Identity?.IsAuthenticated != true)
            {
                return null;
            }

            var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!Guid.TryParse(userId, out var id))
            {
                return null;
            }

            var user = await userManager.FindByIdAsync(id.ToString());
            if (user is null || !user.IsActive || !user.EmailConfirmed)
            {
                return null;
            }

            return user;
        }
        finally
        {
            accessGate.Release();
        }
    }

    public async Task<ApplicationUser?> GetAuthorizedUserAsync(
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        await accessGate.WaitAsync(cancellationToken);
        try
        {
            if (principal.Identity?.IsAuthenticated != true)
            {
                return null;
            }

            var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!Guid.TryParse(userId, out var id))
            {
                return null;
            }

            var user = await userManager.FindByIdAsync(id.ToString());
            if (user is null || !user.IsActive || !user.EmailConfirmed)
            {
                return null;
            }

            var hasTwoFactor = await userManager.GetTwoFactorEnabledAsync(user);
            var hasPasskey = await dbContext
                .Set<IdentityUserPasskey<Guid>>()
                .AsNoTracking()
                .AnyAsync(passkey => passkey.UserId == user.Id, cancellationToken);

            return hasTwoFactor || hasPasskey ? user : null;
        }
        finally
        {
            accessGate.Release();
        }
    }

    public static bool IsInRole(ClaimsPrincipal principal, string role)
    {
        return principal.IsInRole(role);
    }
}
