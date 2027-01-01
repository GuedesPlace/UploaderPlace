using Meldeplattform.Application.Authorization;
using Meldeplattform.Domain;

namespace Meldeplattform.UnitTests;

public sealed class AuthorizationDecisionTests
{
    [Fact]
    public void CanManageGroup_RequiresAdminAndActiveGroup()
    {
        var group = new ReporterGroup("Group", null, DateTimeOffset.UtcNow);

        Assert.True(AuthorizationDecisions.CanManageGroup(true, group));
        Assert.False(AuthorizationDecisions.CanManageGroup(false, group));

        group.Deactivate(DateTimeOffset.UtcNow);
        Assert.False(AuthorizationDecisions.CanManageGroup(true, group));
    }

    [Fact]
    public void CanAccessSurvey_AdminOrSnapshotParticipantOnly()
    {
        var participantId = Guid.NewGuid();
        var foreignId = Guid.NewGuid();
        var survey = new Survey(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Survey",
            null,
            DateTimeOffset.UtcNow,
            [participantId]);

        Assert.True(AuthorizationDecisions.CanAccessSurvey(true, survey, foreignId));
        Assert.True(AuthorizationDecisions.CanAccessSurvey(false, survey, participantId));
        Assert.False(AuthorizationDecisions.CanAccessSurvey(false, survey, foreignId));
    }

    [Fact]
    public void CanModifyOpenSurvey_RequiresAdminAndOpenStatus()
    {
        var survey = new Survey(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Survey",
            null,
            DateTimeOffset.UtcNow,
            []);

        Assert.True(AuthorizationDecisions.CanModifyOpenSurvey(true, survey));
        Assert.False(AuthorizationDecisions.CanModifyOpenSurvey(false, survey));

        survey.Close(DateTimeOffset.UtcNow);
        Assert.False(AuthorizationDecisions.CanModifyOpenSurvey(true, survey));
    }

    [Fact]
    public void CanAccessReport_AdminOrOwnerOnly()
    {
        var ownerId = Guid.NewGuid();
        var foreignId = Guid.NewGuid();
        var report = new Report(
            Guid.NewGuid(),
            ownerId,
            "Report",
            DateTimeOffset.UtcNow);

        Assert.True(AuthorizationDecisions.CanAccessReport(true, report, foreignId));
        Assert.True(AuthorizationDecisions.CanAccessReport(false, report, ownerId));
        Assert.False(AuthorizationDecisions.CanAccessReport(false, report, foreignId));
    }

    [Fact]
    public void CanViewPublishedResult_RequiresPublishedResultAndSnapshotParticipation()
    {
        var participantId = Guid.NewGuid();
        var foreignId = Guid.NewGuid();
        var survey = new Survey(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Survey",
            null,
            DateTimeOffset.UtcNow,
            [participantId]);
        var result = new Result(
            survey.Id,
            Guid.NewGuid(),
            "Result",
            "Content",
            DateTimeOffset.UtcNow);
        result.MarkReadyForPublication(DateTimeOffset.UtcNow);
        result.Publish(DateTimeOffset.UtcNow);

        Assert.True(AuthorizationDecisions.CanViewPublishedResult(true, result, survey, foreignId));
        Assert.True(AuthorizationDecisions.CanViewPublishedResult(false, result, survey, participantId));
        Assert.False(AuthorizationDecisions.CanViewPublishedResult(false, result, survey, foreignId));

        survey.Close(DateTimeOffset.UtcNow);
        Assert.False(AuthorizationDecisions.CanViewPublishedResult(false, result, survey, participantId));

        var draftResult = new Result(
            survey.Id,
            Guid.NewGuid(),
            "Draft",
            "Content",
            DateTimeOffset.UtcNow);
        Assert.False(AuthorizationDecisions.CanViewPublishedResult(false, draftResult, survey, participantId));
    }

    [Fact]
    public void HasNotExpired_DeniesElapsedRetention()
    {
        var report = new Report(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Report",
            DateTimeOffset.UtcNow);
        report.MarkUploaded(DateTimeOffset.UtcNow);

        Assert.True(AuthorizationDecisions.HasNotExpired(
            report,
            report.ExpiresAtUtc!.Value.AddTicks(-1)));
        Assert.False(AuthorizationDecisions.HasNotExpired(
            report,
            report.ExpiresAtUtc!.Value));
    }
}
