using System.Security.Claims;
using Meldeplattform.Application.Authorization;
using Microsoft.AspNetCore.Identity;

namespace Meldeplattform.Infrastructure.Identity;

public sealed class AuthorizationPrincipalVerifier
{
    public async Task<ApplicationUser?> GetActiveUserAsync(
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (principal.Identity?.IsAuthenticated != true ||
            principal.FindFirstValue("active_account") != "true")
        {
            return null;
        }

        return await Task.FromResult<ApplicationUser?>(
            new ApplicationUser
            {
                Id = Guid.Parse(principal.FindFirstValue(ClaimTypes.NameIdentifier)!),
                UserName = principal.Identity.Name,
                IsActive = true,
                EmailConfirmed = true
            });
    }

    public async Task<ApplicationUser?> GetAuthorizedUserAsync(
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (principal.Identity?.IsAuthenticated != true ||
            principal.FindFirstValue("active_account") != "true" ||
            principal.FindFirstValue("mfa_configured") != "true")
        {
            return null;
        }

        return await GetActiveUserAsync(principal, cancellationToken);
    }

    public static bool IsInRole(ClaimsPrincipal principal, string role)
    {
        return principal.IsInRole(role);
    }
}
