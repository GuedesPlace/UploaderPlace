using System.Security.Cryptography;
using Meldeplattform.Application.Identity;
using Meldeplattform.Application.Persistence;
using Meldeplattform.Application.Authorization;
using Meldeplattform.Domain;
using Meldeplattform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Meldeplattform.Application.Audit;

namespace Meldeplattform.Infrastructure.Identity;

public sealed class UserAdministrationService(
    ApplicationDbContext dbContext,
    UserManager<ApplicationUser> userManager,
    IInvitationRepository invitationRepository,
    ILogger<UserAdministrationService> logger,
    IAuditRecorder auditRecorder) : IUserAdministrationService
{
    private static readonly TimeSpan InvitationLifetime = TimeSpan.FromHours(24);

    public async Task<IReadOnlyCollection<UserProfile>> ListUsersAsync(
        Guid actorUserId,
        CancellationToken cancellationToken = default)
    {
        var users = await userManager.Users
            .AsNoTracking()
            .OrderBy(user => user.UserName)
            .ToListAsync(cancellationToken);

        var userIds = users.Select(user => user.Id).ToArray();
        var invitations = await dbContext.Invitations
            .AsNoTracking()
            .Include(invitation => invitation.GroupSelections)
            .Include(invitation => invitation.SurveySelections)
            .Where(invitation => userIds.Contains(invitation.UserId))
            .ToListAsync(cancellationToken);
        var now = DateTimeOffset.UtcNow;
        var latestInvitations = invitations
            .GroupBy(invitation => invitation.UserId)
            .ToDictionary(
                group => group.Key,
                group => group.OrderByDescending(invitation => invitation.CreatedAtUtc).First());

        var profiles = new List<UserProfile>(users.Count);
        foreach (var user in users)
        {
            var roles = await userManager.GetRolesAsync(user);
            latestInvitations.TryGetValue(user.Id, out var invitation);
            var invitationStatus = invitation is null
                ? "Keine Einladung"
                : invitation.UsedAtUtc is not null
                    ? "Angenommen"
                    : invitation.Revoked
                        ? "Widerrufen"
                        : invitation.ExpiresAtUtc <= now
                            ? "Abgelaufen"
                            : "Ausstehend";
            profiles.Add(new UserProfile(
                user.Id,
                user.UserName ?? string.Empty,
                user.Email ?? string.Empty,
                user.PhoneNumber,
                user.IsActive,
                user.EmailConfirmed,
                roles.ToArray(),
                invitation?.Id,
                invitationStatus,
                invitation?.ExpiresAtUtc));
        }

        logger.LogInformation("Admin '{ActorUserId}' listed {Count} users.", actorUserId, users.Count);
        return profiles;
    }

    public async Task<InvitationCreationResult> CreateInvitationAsync(
        Guid actorUserId,
        string userName,
        string email,
        string? phoneNumber,
        IReadOnlyCollection<Guid> reporterGroupIds,
        IReadOnlyCollection<Guid>? openSurveyIds,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (reporterGroupIds.Count == 0)
        {
            throw new ArgumentException("At least one reporter group is required.", nameof(reporterGroupIds));
        }

        userName = userName.Trim();
        email = email.Trim();
        if (string.IsNullOrWhiteSpace(userName) || string.IsNullOrWhiteSpace(email))
        {
            throw new ArgumentException("User name and email are required.");
        }

        if (await userManager.FindByNameAsync(userName) is not null ||
            await userManager.FindByEmailAsync(email) is not null)
        {
            throw new InvalidOperationException("A user with this identity already exists.");
        }

        var activeGroups = await dbContext.ReporterGroups
            .Where(group => reporterGroupIds.Contains(group.Id) && group.IsActive)
            .Select(group => group.Id)
            .ToListAsync(cancellationToken);
        if (activeGroups.Count != reporterGroupIds.Distinct().Count())
        {
            throw new InvalidOperationException("One or more reporter groups are inactive or unknown.");
        }

        var selectedSurveys = openSurveyIds is null
            ? []
            : await dbContext.Surveys
                .Where(survey =>
                    openSurveyIds.Contains(survey.Id) &&
                    survey.Status == SurveyStatus.Open &&
                    activeGroups.Contains(survey.ReporterGroupId))
                .Select(survey => survey.Id)
                .ToListAsync(cancellationToken);
        if (openSurveyIds is not null &&
            selectedSurveys.Count != openSurveyIds.Distinct().Count())
        {
            throw new InvalidOperationException("One or more survey selections are invalid.");
        }

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = userName,
            NormalizedUserName = userName.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            PhoneNumber = string.IsNullOrWhiteSpace(phoneNumber) ? null : phoneNumber.Trim(),
            EmailConfirmed = false,
            IsActive = false,
            LockoutEnabled = true,
            SecurityStamp = Guid.NewGuid().ToString("N")
        };
        var placeholderPassword = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
        var createResult = await userManager.CreateAsync(user, placeholderPassword);
        if (!createResult.Succeeded)
        {
            throw new InvalidOperationException(
                "The user could not be created: " +
                string.Join("; ", createResult.Errors.Select(error => error.Description)));
        }

        var roleResult = await userManager.AddToRoleAsync(user, AuthorizationRoles.Reporter);
        if (!roleResult.Succeeded)
        {
            throw new InvalidOperationException("The reporter role could not be assigned.");
        }

        var tokenBytes = RandomNumberGenerator.GetBytes(32);
        var token = Convert.ToHexString(tokenBytes).ToLowerInvariant();
        var tokenHash = SHA256.HashData(tokenBytes);
        var now = DateTimeOffset.UtcNow;
        var invitation = new Invitation(
            user.Id,
            tokenHash,
            actorUserId,
            now,
            now.Add(InvitationLifetime),
            activeGroups,
            selectedSurveys);
        invitationRepository.Add(invitation);
        await dbContext.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "Admin '{ActorUserId}' created invitation '{InvitationId}' for user '{UserId}'.",
            actorUserId,
            invitation.Id,
            user.Id);
        await auditRecorder.RecordAsync(
            new AuditRecord(
                actorUserId,
                AuditActions.InvitationCreated,
                "Invitation",
                invitation.Id.ToString(),
                "Succeeded",
                new Dictionary<string, string?> { ["count"] = activeGroups.Count.ToString() }),
            cancellationToken);
        return new InvitationCreationResult(invitation.Id, user.Id, token);
    }

    public async Task<InvitationCreationResult?> RegenerateInvitationAsync(
        Guid actorUserId,
        Guid targetUserId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var actor = await userManager.FindByIdAsync(actorUserId.ToString());
        if (actor is null ||
            !await userManager.IsInRoleAsync(actor, AuthorizationRoles.Admin))
        {
            return null;
        }

        var user = await userManager.FindByIdAsync(targetUserId.ToString());
        if (user is null || user.IsActive || user.EmailConfirmed)
        {
            return null;
        }

        var latestInvitation = await dbContext.Invitations
            .Include(invitation => invitation.GroupSelections)
            .Include(invitation => invitation.SurveySelections)
            .Where(invitation => invitation.UserId == targetUserId)
            .OrderByDescending(invitation => invitation.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);
        if (latestInvitation is null)
        {
            return null;
        }

        var now = DateTimeOffset.UtcNow;
        var activeInvitations = await dbContext.Invitations
            .Where(invitation =>
                invitation.UserId == targetUserId &&
                invitation.UsedAtUtc == null &&
                !invitation.Revoked)
            .ToListAsync(cancellationToken);
        foreach (var invitation in activeInvitations)
        {
            invitation.Revoke(now);
        }

        var tokenBytes = RandomNumberGenerator.GetBytes(32);
        var token = Convert.ToHexString(tokenBytes).ToLowerInvariant();
        var tokenHash = SHA256.HashData(tokenBytes);
        var selectedGroupIds = latestInvitation.GroupSelections
            .Select(selection => selection.ReporterGroupId)
            .Distinct()
            .ToArray();
        var activeGroupIds = await dbContext.ReporterGroups
            .Where(group => selectedGroupIds.Contains(group.Id) && group.IsActive)
            .Select(group => group.Id)
            .ToListAsync(cancellationToken);
        if (activeGroupIds.Count == 0)
        {
            return null;
        }

        var selectedSurveyIds = latestInvitation.SurveySelections
            .Select(selection => selection.SurveyId)
            .Distinct()
            .ToArray();
        var openSurveyIds = await dbContext.Surveys
            .Where(survey =>
                selectedSurveyIds.Contains(survey.Id) &&
                survey.Status == SurveyStatus.Open &&
                activeGroupIds.Contains(survey.ReporterGroupId))
            .Select(survey => survey.Id)
            .ToListAsync(cancellationToken);

        var replacement = new Invitation(
            targetUserId,
            tokenHash,
            actorUserId,
            now,
            now.Add(InvitationLifetime),
            activeGroupIds,
            openSurveyIds);
        dbContext.Invitations.Add(replacement);
        await dbContext.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "Admin '{ActorUserId}' regenerated invitation '{InvitationId}' for user '{UserId}'.",
            actorUserId,
            replacement.Id,
            targetUserId);
        await auditRecorder.RecordAsync(
            new AuditRecord(
                actorUserId,
                AuditActions.InvitationRegenerated,
                "Invitation",
                replacement.Id.ToString(),
                "Succeeded"),
            cancellationToken);
        return new InvitationCreationResult(replacement.Id, targetUserId, token);
    }

    public async Task<bool> ActivateInvitationAsync(
        Guid invitationId,
        string token,
        string password,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var invitation = await invitationRepository.FindByIdAsync(invitationId, cancellationToken);
        if (invitation is null)
        {
            return false;
        }

        var now = DateTimeOffset.UtcNow;
        if (!invitation.IsActive(now))
        {
            return false;
        }

        if (!TryDecodeToken(token, out var tokenBytes))
        {
            return false;
        }

        var suppliedHash = SHA256.HashData(tokenBytes);
        if (!CryptographicOperations.FixedTimeEquals(suppliedHash, invitation.TokenHash))
        {
            return false;
        }

        var user = await userManager.FindByIdAsync(invitation.UserId.ToString());
        if (user is null || user.IsActive)
        {
            return false;
        }

        var removeResult = await userManager.RemovePasswordAsync(user);
        if (!removeResult.Succeeded)
        {
            return false;
        }

        var addPasswordResult = await userManager.AddPasswordAsync(user, password);
        if (!addPasswordResult.Succeeded)
        {
            return false;
        }

        user.EmailConfirmed = true;
        var updateResult = await userManager.UpdateAsync(user);
        if (!updateResult.Succeeded)
        {
            return false;
        }

        foreach (var selection in invitation.GroupSelections)
        {
            var membership = dbContext.ReporterGroupMemberships
                .SingleOrDefault(item =>
                    item.ReporterGroupId == selection.ReporterGroupId &&
                    item.UserId == user.Id &&
                    item.LeftAtUtc == null);
            if (membership is null)
            {
                dbContext.ReporterGroupMemberships.Add(
                    new ReporterGroupMembership(selection.ReporterGroupId, user.Id, now));
            }
        }

        foreach (var selection in invitation.SurveySelections)
        {
            var exists = await dbContext.SurveyParticipants
                .AnyAsync(participant =>
                    participant.SurveyId == selection.SurveyId &&
                    participant.UserId == user.Id,
                    cancellationToken);
            if (!exists)
            {
                dbContext.SurveyParticipants.Add(
                    new SurveyParticipant(selection.SurveyId, user.Id, now, "InvitationAccepted"));
            }
        }

        invitation.MarkUsed(now);
        await dbContext.SaveChangesAsync(cancellationToken);

        await userManager.UpdateSecurityStampAsync(user);
        logger.LogInformation(
            "Invitation '{InvitationId}' was activated for user '{UserId}'.",
            invitation.Id,
            user.Id);
        await auditRecorder.RecordAsync(
            new AuditRecord(
                user.Id,
                AuditActions.InvitationAccepted,
                "Invitation",
                invitation.Id.ToString(),
                "Succeeded"),
            cancellationToken);
        return true;
    }

    public async Task<bool> UpdateProfileAsync(
        Guid actorUserId,
        Guid targetUserId,
        string userName,
        string email,
        string? phoneNumber,
        CancellationToken cancellationToken = default)
    {
        if (actorUserId != targetUserId)
        {
            var actor = await userManager.FindByIdAsync(actorUserId.ToString());
            if (actor is null || !await userManager.IsInRoleAsync(actor, AuthorizationRoles.Admin))
            {
                return false;
            }
        }

        var user = await userManager.FindByIdAsync(targetUserId.ToString());
        if (user is null)
        {
            return false;
        }

        userName = userName.Trim();
        email = email.Trim();
        if (string.IsNullOrWhiteSpace(userName) || string.IsNullOrWhiteSpace(email))
        {
            return false;
        }

        user.UserName = userName;
        user.NormalizedUserName = userName.ToUpperInvariant();
        user.Email = email;
        user.NormalizedEmail = email.ToUpperInvariant();
        user.PhoneNumber = string.IsNullOrWhiteSpace(phoneNumber) ? null : phoneNumber.Trim();

        var result = await userManager.UpdateAsync(user);
        if (result.Succeeded)
        {
            await userManager.UpdateSecurityStampAsync(user);
            logger.LogInformation(
                "User '{ActorUserId}' updated profile '{TargetUserId}'.",
                actorUserId,
                targetUserId);
        }

        return result.Succeeded;
    }

    public async Task<bool> SetAccountActiveAsync(
        Guid actorUserId,
        Guid targetUserId,
        bool isActive,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var actor = await userManager.FindByIdAsync(actorUserId.ToString());
        if (actor is null || !await userManager.IsInRoleAsync(actor, AuthorizationRoles.Admin))
        {
            return false;
        }

        var target = await userManager.FindByIdAsync(targetUserId.ToString());
        if (target is null)
        {
            return false;
        }

        if (isActive)
        {
            var passkeyConfigured = await dbContext
                .Set<IdentityUserPasskey<Guid>>()
                .AsNoTracking()
                .AnyAsync(passkey => passkey.UserId == target.Id, cancellationToken);
            if (!target.EmailConfirmed || (!target.TwoFactorEnabled && !passkeyConfigured))
            {
                return false;
            }
        }

        target.IsActive = isActive;
        var result = await userManager.UpdateAsync(target);
        if (result.Succeeded)
        {
            await userManager.UpdateSecurityStampAsync(target);
            logger.LogInformation(
                "Admin '{ActorUserId}' set account '{TargetUserId}' active={IsActive}.",
                actorUserId,
                targetUserId,
                isActive);
            await auditRecorder.RecordAsync(
                new AuditRecord(
                    actorUserId,
                    isActive ? AuditActions.AccountActivated : AuditActions.AccountDeactivated,
                    "Account",
                    targetUserId.ToString(),
                    "Succeeded"),
                cancellationToken);
        }

        return result.Succeeded;
    }

    public async Task<bool> ChangePasswordAsync(
        Guid actorUserId,
        Guid targetUserId,
        string currentPassword,
        string newPassword,
        CancellationToken cancellationToken = default)
    {
        if (actorUserId != targetUserId)
        {
            return false;
        }

        var user = await userManager.FindByIdAsync(targetUserId.ToString());
        return user is not null &&
               (await userManager.ChangePasswordAsync(
                   user,
                   currentPassword,
                   newPassword)).Succeeded;
    }

    public async Task<bool> ResetPasswordAsync(
        Guid actorUserId,
        Guid targetUserId,
        string newPassword,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var actor = await userManager.FindByIdAsync(actorUserId.ToString());
        if (actor is null || !await userManager.IsInRoleAsync(actor, AuthorizationRoles.Admin))
        {
            return false;
        }

        var target = await userManager.FindByIdAsync(targetUserId.ToString());
        if (target is null)
        {
            return false;
        }

        var token = await userManager.GeneratePasswordResetTokenAsync(target);
        var result = await userManager.ResetPasswordAsync(target, token, newPassword);
        if (result.Succeeded)
        {
            target.IsActive = false;
            target.TwoFactorEnabled = false;
            await dbContext
                .Set<IdentityUserPasskey<Guid>>()
                .Where(passkey => passkey.UserId == target.Id)
                .ExecuteDeleteAsync(cancellationToken);
            await userManager.UpdateAsync(target);
            await userManager.UpdateSecurityStampAsync(target);
            logger.LogWarning(
                "Admin '{ActorUserId}' reset password for '{TargetUserId}'.",
                actorUserId,
                targetUserId);
            await auditRecorder.RecordAsync(
                new AuditRecord(
                    actorUserId,
                    AuditActions.AccountReset,
                    "Account",
                    targetUserId.ToString(),
                    "Succeeded"),
                cancellationToken);
        }

        return result.Succeeded;
    }

    private static bool TryDecodeToken(string token, out byte[] tokenBytes)
    {
        tokenBytes = [];
        if (string.IsNullOrWhiteSpace(token) || token.Length != 64)
        {
            return false;
        }

        try
        {
            tokenBytes = Convert.FromHexString(token);
            return tokenBytes.Length == 32;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
