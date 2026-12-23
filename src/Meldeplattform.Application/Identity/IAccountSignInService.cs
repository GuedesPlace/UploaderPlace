namespace Meldeplattform.Application.Identity;

public interface IAccountSignInService
{
    Task<AccountSignInResult> PasswordSignInAsync(
        string userName,
        string password,
        CancellationToken cancellationToken = default);

    Task<AccountSignInResult> PasskeySignInAsync(
        string credentialJson,
        CancellationToken cancellationToken = default);

    Task SignOutAsync(CancellationToken cancellationToken = default);
}

public enum AccountSignInResult
{
    Succeeded,
    InvalidCredentials,
    LockedOut,
    RequiresTwoFactor
}
