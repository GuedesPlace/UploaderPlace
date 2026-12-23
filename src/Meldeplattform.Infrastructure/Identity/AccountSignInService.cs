using Meldeplattform.Application.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Http;
using System.Security.Claims;

namespace Meldeplattform.Infrastructure.Identity;

public sealed class AccountSignInService(
    SignInManager<ApplicationUser> signInManager,
    UserManager<ApplicationUser> userManager,
    IHttpContextAccessor? httpContextAccessor = null) : IAccountSignInService
{
    public async Task<AccountSignInResult> PasswordSignInAsync(
        string userName,
        string password,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var user = await userManager.FindByNameAsync(userName);
        if (user is null || !user.IsActive)
        {
            return AccountSignInResult.InvalidCredentials;
        }

        var result = await signInManager.PasswordSignInAsync(
            user,
            password,
            isPersistent: false,
            lockoutOnFailure: true);

        if (result.Succeeded)
        {
            return AccountSignInResult.Succeeded;
        }

        return result.IsLockedOut
            ? AccountSignInResult.LockedOut
            : result.RequiresTwoFactor
                ? AccountSignInResult.RequiresTwoFactor
                : AccountSignInResult.InvalidCredentials;
    }

    public async Task<AccountSignInResult> PasskeySignInAsync(
        string credentialJson,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = await signInManager.PasskeySignInAsync(credentialJson);
        if (result.Succeeded)
        {
            var principal = httpContextAccessor?.HttpContext?.User;
            var userId = principal?.FindFirstValue(ClaimTypes.NameIdentifier);
            if (Guid.TryParse(userId, out var id))
            {
                var user = await userManager.FindByIdAsync(id.ToString());
                if (user is null || !user.IsActive || !user.EmailConfirmed)
                {
                    await signInManager.SignOutAsync();
                    return AccountSignInResult.InvalidCredentials;
                }
            }
            else
            {
                await signInManager.SignOutAsync();
                return AccountSignInResult.InvalidCredentials;
            }

            return AccountSignInResult.Succeeded;
        }

        return result.IsLockedOut
            ? AccountSignInResult.LockedOut
            : result.RequiresTwoFactor
                ? AccountSignInResult.RequiresTwoFactor
                : AccountSignInResult.InvalidCredentials;
    }

    public Task SignOutAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return signInManager.SignOutAsync();
    }
}
