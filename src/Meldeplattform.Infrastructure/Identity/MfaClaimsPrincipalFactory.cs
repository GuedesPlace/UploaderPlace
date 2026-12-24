using System.Security.Claims;
using Meldeplattform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Meldeplattform.Infrastructure.Identity;

public sealed class MfaClaimsPrincipalFactory(
    UserManager<ApplicationUser> userManager,
    RoleManager<IdentityRole<Guid>> roleManager,
    IOptions<IdentityOptions> options,
    ApplicationDbContext dbContext)
    : UserClaimsPrincipalFactory<ApplicationUser, IdentityRole<Guid>>(
        userManager,
        roleManager,
        options)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        identity.AddClaim(new Claim("active_account", user.IsActive && user.EmailConfirmed ? "true" : "false"));

        var hasPasskey = await dbContext
            .Set<IdentityUserPasskey<Guid>>()
            .AsNoTracking()
            .AnyAsync(passkey => passkey.UserId == user.Id);

        identity.AddClaim(new Claim(
            "mfa_configured",
            user.TwoFactorEnabled || hasPasskey ? "true" : "false"));

        return identity;
    }
}
