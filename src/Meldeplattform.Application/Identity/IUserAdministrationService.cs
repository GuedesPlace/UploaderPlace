namespace Meldeplattform.Application.Identity;

public interface IUserAdministrationService
{
    Task<IReadOnlyCollection<UserProfile>> ListUsersAsync(
        Guid actorUserId,
        CancellationToken cancellationToken = default);

    Task<InvitationCreationResult?> RegenerateInvitationAsync(
        Guid actorUserId,
        Guid targetUserId,
        CancellationToken cancellationToken = default);

    Task<InvitationCreationResult> CreateInvitationAsync(
        Guid actorUserId,
        string userName,
        string email,
        string? phoneNumber,
        IReadOnlyCollection<Guid> reporterGroupIds,
        IReadOnlyCollection<Guid>? openSurveyIds,
        CancellationToken cancellationToken = default);

    Task<bool> ActivateInvitationAsync(
        Guid invitationId,
        string token,
        string password,
        CancellationToken cancellationToken = default);

    Task<bool> UpdateProfileAsync(
        Guid actorUserId,
        Guid targetUserId,
        string userName,
        string email,
        string? phoneNumber,
        CancellationToken cancellationToken = default);

    Task<bool> SetAccountActiveAsync(
        Guid actorUserId,
        Guid targetUserId,
        bool isActive,
        CancellationToken cancellationToken = default);

    Task<bool> ChangePasswordAsync(
        Guid actorUserId,
        Guid targetUserId,
        string currentPassword,
        string newPassword,
        CancellationToken cancellationToken = default);

    Task<bool> ResetPasswordAsync(
        Guid actorUserId,
        Guid targetUserId,
        string newPassword,
        CancellationToken cancellationToken = default);
}

public sealed record UserProfile(
    Guid Id,
    string UserName,
    string Email,
    string? PhoneNumber,
    bool IsActive,
    bool EmailConfirmed,
    IReadOnlyCollection<string> Roles,
    Guid? InvitationId,
    string InvitationStatus,
    DateTimeOffset? InvitationExpiresAtUtc);

public sealed record InvitationCreationResult(
    Guid InvitationId,
    Guid UserId,
    string Token);
