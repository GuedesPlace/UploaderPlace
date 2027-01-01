using Meldeplattform.Application.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using System.Security.Claims;
using System.Buffers.Text;
using System.Text.Json;
using Meldeplattform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Meldeplattform.Application.Audit;

namespace Meldeplattform.Infrastructure.Identity;

public sealed class AccountSignInService(
    SignInManager<ApplicationUser> signInManager,
    UserManager<ApplicationUser> userManager,
    ApplicationDbContext dbContext,
    IHttpContextAccessor httpContextAccessor,
    ILogger<AccountSignInService> logger,
    IAuditRecorder auditRecorder) : IAccountSignInService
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
            await auditRecorder.RecordAsync(
                new AuditRecord(user.Id, AuditActions.Login, "Account", user.Id.ToString(), "Succeeded"),
                cancellationToken);
            return AccountSignInResult.Succeeded;
        }

        await auditRecorder.RecordAsync(
            new AuditRecord(
                user.Id,
                AuditActions.Login,
                "Account",
                user.Id.ToString(),
                result.IsLockedOut ? "LockedOut" : result.RequiresTwoFactor ? "MfaRequired" : "Failed"),
            cancellationToken);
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
            ApplicationUser? user = null;
            var credentialId = TryReadCredentialId(credentialJson);
            if (credentialId is not null)
            {
                var passkeys = await dbContext
                    .Set<IdentityUserPasskey<Guid>>()
                    .AsNoTracking()
                    .ToListAsync(cancellationToken);
                var passkey = passkeys.FirstOrDefault(item =>
                    item.CredentialId.AsSpan().SequenceEqual(credentialId));
                if (passkey is not null)
                {
                    user = await userManager.FindByIdAsync(passkey.UserId.ToString());
                }
            }

            if (user is null)
            {
                var principalUserId = httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (Guid.TryParse(principalUserId, out var principalId))
                {
                    user = await userManager.FindByIdAsync(principalId.ToString());
                }
                if (user is null)
                {
                    logger.LogWarning("Passkey sign-in rejected because no passkey owner could be resolved.");
                    await signInManager.SignOutAsync();
                    return AccountSignInResult.InvalidCredentials;
                }
            }

            if (!user.IsActive || !user.EmailConfirmed)
            {
                logger.LogWarning(
                    "Passkey sign-in rejected after assertion because user '{UserId}' is inactive or unconfirmed.",
                    user.Id);
                await signInManager.SignOutAsync();
                return AccountSignInResult.InvalidCredentials;
            }

            logger.LogInformation("Passkey sign-in succeeded for user '{UserId}'.", user.Id);
            await auditRecorder.RecordAsync(
                new AuditRecord(user.Id, AuditActions.Login, "Account", user.Id.ToString(), "Succeeded"),
                cancellationToken);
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

    private static byte[]? TryReadCredentialId(string credentialJson)
    {
        try
        {
            using var document = JsonDocument.Parse(credentialJson);
            if (!document.RootElement.TryGetProperty("id", out var idElement))
            {
                return null;
            }

            var encodedId = idElement.GetString();
            return string.IsNullOrWhiteSpace(encodedId)
                ? null
                : Base64Url.DecodeFromChars(encodedId);
        }
        catch (JsonException)
        {
            return null;
        }
        catch (FormatException)
        {
            return null;
        }
    }

    public async Task SignOutAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var principalUserId = httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier);
        Guid? actorId = Guid.TryParse(principalUserId, out var parsed) ? parsed : null;
        await signInManager.SignOutAsync();
        await auditRecorder.RecordAsync(
            new AuditRecord(actorId, AuditActions.Logout, "Session", null, "Succeeded"),
            cancellationToken);
    }
}
