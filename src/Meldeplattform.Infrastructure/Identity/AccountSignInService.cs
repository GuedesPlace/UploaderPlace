using Meldeplattform.Application.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Http;
using System.Security.Claims;
using Microsoft.Extensions.Logging;

namespace Meldeplattform.Infrastructure.Identity;

public sealed class AccountSignInService(
    SignInManager<ApplicationUser> signInManager,
    UserManager<ApplicationUser> userManager,
    IHttpContextAccessor httpContextAccessor,
    ILogger<AccountSignInService> logger) : IAccountSignInService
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
            logger.LogWarning("Password sign-in rejected for unknown or inactive user '{UserName}'.", userName);
            return AccountSignInResult.InvalidCredentials;
        }

        var result = await signInManager.PasswordSignInAsync(
            user,
            password,
            isPersistent: false,
            lockoutOnFailure: true);

        if (result.Succeeded)
        {
            logger.LogInformation("Password sign-in succeeded for user '{UserId}'.", user.Id);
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

        // Passkey assertion is a primary factor in ASP.NET Core Identity. No additional
        // authenticator challenge should be required on successful passkey sign-in.
        var result = await signInManager.PasskeySignInAsync(credentialJson);
        if (result.Succeeded)
        {
            var principal = httpContextAccessor.HttpContext?.User;
            var userId = principal?.FindFirstValue(ClaimTypes.NameIdentifier);
            if (Guid.TryParse(userId, out var id))
            {
                var user = await userManager.FindByIdAsync(id.ToString());
                if (user is null || !user.IsActive || !user.EmailConfirmed)
                {
                    logger.LogWarning(
                        "Passkey sign-in rejected after assertion because user '{UserId}' is inactive or unconfirmed.",
                        id);
                    await signInManager.SignOutAsync();
                    return AccountSignInResult.InvalidCredentials;
                }
            }
            else
            {
                logger.LogWarning("Passkey sign-in rejected because no authenticated user principal is present.");
                await signInManager.SignOutAsync();
                return AccountSignInResult.InvalidCredentials;
            }

            logger.LogInformation("Passkey sign-in succeeded for user '{UserId}'.", id);
            return AccountSignInResult.Succeeded;
        }

        if (result.RequiresTwoFactor)
        {
            logger.LogWarning("Passkey sign-in unexpectedly requested an additional second factor.");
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
