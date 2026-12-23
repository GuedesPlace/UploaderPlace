using Microsoft.AspNetCore.Authorization;

namespace Meldeplattform.Application.Authorization;

public sealed class ActiveAccountRequirement : IAuthorizationRequirement;

public sealed class MfaConfiguredRequirement : IAuthorizationRequirement;

public sealed class GroupManagementRequirement : IAuthorizationRequirement;

public sealed class SurveyParticipationRequirement : IAuthorizationRequirement;

public sealed class OpenSurveyRequirement : IAuthorizationRequirement;

public sealed class ReportOwnerRequirement : IAuthorizationRequirement;

public sealed class UploadedFileOwnerRequirement : IAuthorizationRequirement;

public sealed class PublishedResultParticipantRequirement : IAuthorizationRequirement;
