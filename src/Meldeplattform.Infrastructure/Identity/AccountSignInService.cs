using Meldeplattform.Application.Identity;
using Microsoft.AspNetCore.Identity;

namespace Meldeplattform.Infrastructure.Identity;

public sealed class AccountSignInService(
    SignInManager<ApplicationUser> signInManager,
    UserManager<ApplicationUser> userManager) : IAccountSignInService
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

        if (await userManager.IsLockedOutAsync(user))
        {
            return AccountSignInResult.LockedOut;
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
            : AccountSignInResult.InvalidCredentials;
    }

    public Task SignOutAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return signInManager.SignOutAsync();
    }
}
