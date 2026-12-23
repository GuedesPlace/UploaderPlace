using Meldeplattform.Application.Authorization;
using Meldeplattform.Domain;
using Meldeplattform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

namespace Meldeplattform.Infrastructure.Identity;

public sealed class GroupManagementAuthorizationHandler(
    AuthorizationPrincipalVerifier principalVerifier)
    : AuthorizationHandler<GroupManagementRequirement, ReporterGroup>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        GroupManagementRequirement requirement,
        ReporterGroup resource)
    {
        var user = await principalVerifier.GetAuthorizedUserAsync(context.User);
        var isAdmin = AuthorizationPrincipalVerifier.IsInRole(context.User, AuthorizationRoles.Admin);
        if (user is not null &&
            AuthorizationDecisions.CanManageGroup(isAdmin, resource))
        {
            context.Succeed(requirement);
        }
    }
}

public sealed class SurveyParticipationAuthorizationHandler(
    AuthorizationPrincipalVerifier principalVerifier)
    : AuthorizationHandler<SurveyParticipationRequirement, Survey>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        SurveyParticipationRequirement requirement,
        Survey resource)
    {
        var user = await principalVerifier.GetAuthorizedUserAsync(context.User);
        if (user is null)
        {
            return;
        }

        var isAdmin = AuthorizationPrincipalVerifier.IsInRole(context.User, AuthorizationRoles.Admin);
        if (AuthorizationDecisions.CanAccessSurvey(isAdmin, resource, user.Id))
        {
            context.Succeed(requirement);
        }
    }
}

public sealed class OpenSurveyAuthorizationHandler(
    AuthorizationPrincipalVerifier principalVerifier)
    : AuthorizationHandler<OpenSurveyRequirement, Survey>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        OpenSurveyRequirement requirement,
        Survey resource)
    {
        var user = await principalVerifier.GetAuthorizedUserAsync(context.User);
        var isAdmin = AuthorizationPrincipalVerifier.IsInRole(context.User, AuthorizationRoles.Admin);
        if (user is not null &&
            AuthorizationDecisions.CanModifyOpenSurvey(isAdmin, resource))
        {
            context.Succeed(requirement);
        }
    }
}

public sealed class ReportOwnerAuthorizationHandler(
    AuthorizationPrincipalVerifier principalVerifier)
    : AuthorizationHandler<ReportOwnerRequirement, Report>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        ReportOwnerRequirement requirement,
        Report resource)
    {
        var user = await principalVerifier.GetAuthorizedUserAsync(context.User);
        var isAdmin = AuthorizationPrincipalVerifier.IsInRole(context.User, AuthorizationRoles.Admin);
        if (user is not null &&
            AuthorizationDecisions.CanAccessReport(isAdmin, resource, user.Id))
        {
            context.Succeed(requirement);
        }
    }
}

public sealed class UploadedFileOwnerAuthorizationHandler(
    AuthorizationPrincipalVerifier principalVerifier,
    ApplicationDbContext dbContext)
    : AuthorizationHandler<UploadedFileOwnerRequirement, UploadedFile>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        UploadedFileOwnerRequirement requirement,
        UploadedFile resource)
    {
        var user = await principalVerifier.GetAuthorizedUserAsync(context.User);
        if (user is null)
        {
            return;
        }

        var report = await dbContext.Reports
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == resource.ReportId);

        var isAdmin = AuthorizationPrincipalVerifier.IsInRole(context.User, AuthorizationRoles.Admin);
        if (report is not null &&
            AuthorizationDecisions.CanAccessReport(isAdmin, report, user.Id) &&
            AuthorizationDecisions.HasNotExpired(report, DateTimeOffset.UtcNow))
        {
            context.Succeed(requirement);
        }
    }
}

public sealed class PublishedResultParticipantAuthorizationHandler(
    AuthorizationPrincipalVerifier principalVerifier,
    ApplicationDbContext dbContext)
    : AuthorizationHandler<PublishedResultParticipantRequirement, Result>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        PublishedResultParticipantRequirement requirement,
        Result resource)
    {
        var user = await principalVerifier.GetAuthorizedUserAsync(context.User);
        if (user is null)
        {
            return;
        }

        var isAdmin = AuthorizationPrincipalVerifier.IsInRole(context.User, AuthorizationRoles.Admin);
        if (isAdmin)
        {
            context.Succeed(requirement);
            return;
        }

        var survey = await dbContext.Surveys
            .AsNoTracking()
            .Include(item => item.Participants)
            .SingleOrDefaultAsync(item => item.Id == resource.SurveyId);

        if (survey is not null &&
            AuthorizationDecisions.CanViewPublishedResult(isAdmin, resource, survey, user.Id))
        {
            context.Succeed(requirement);
        }
    }
}
