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
    public async Task<ApplicationUser?> GetActiveUserAsync(
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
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

    public async Task<ApplicationUser?> GetAuthorizedUserAsync(
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        var user = await GetActiveUserAsync(principal, cancellationToken);
        if (user is null)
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

    public static bool IsInRole(ClaimsPrincipal principal, string role)
    {
        return principal.IsInRole(role);
    }
}
