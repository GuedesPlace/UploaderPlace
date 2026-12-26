using Meldeplattform.Domain;

namespace Meldeplattform.Application.Authorization;

public static class AuthorizationDecisions
{
    public static bool CanManageGroup(bool isAdmin, ReporterGroup group)
    {
        return isAdmin && group.IsActive;
    }

    public static bool CanAccessSurvey(bool isAdmin, Survey survey, Guid userId)
    {
        return isAdmin ||
               survey.Participants.Any(participant => participant.UserId == userId);
    }

    public static bool CanModifyOpenSurvey(bool isAdmin, Survey survey)
    {
        return isAdmin && survey.Status == SurveyStatus.Open;
    }

    public static bool CanAccessReport(bool isAdmin, Report report, Guid userId)
    {
        return isAdmin || report.OwnerUserId == userId;
    }

    public static bool CanViewPublishedResult(
        bool isAdmin,
        Result result,
        Survey survey,
        Guid userId)
    {
        return isAdmin ||
               (result.Status == ResultStatus.Published &&
                result.SurveyId == survey.Id &&
                survey.Status == SurveyStatus.Open &&
                survey.Participants.Any(participant => participant.UserId == userId));
    }

    public static bool HasNotExpired(Report report, DateTimeOffset nowUtc)
    {
        return !RetentionPolicy.IsExpired(report.ExpiresAtUtc, nowUtc);
    }
}
