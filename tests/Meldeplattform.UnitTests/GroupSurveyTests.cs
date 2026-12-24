using Meldeplattform.Domain;

namespace Meldeplattform.UnitTests;

public sealed class GroupSurveyTests
{
    [Fact]
    public void Survey_CapturesUniqueActiveMemberSnapshot()
    {
        var now = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var memberId = Guid.NewGuid();
        var survey = new Survey(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Snapshot",
            null,
            now,
            [memberId, memberId]);

        Assert.Single(survey.Participants);
        Assert.Equal(memberId, survey.Participants.Single().UserId);
        Assert.Equal("SurveyCreated", survey.Participants.Single().AdmissionSource);
    }

    [Fact]
    public void Invitation_RequiresAtLeastOneGroup()
    {
        var now = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

        Assert.Throws<ArgumentException>(() => new Invitation(
            Guid.NewGuid(),
            Enumerable.Repeat((byte)0x5a, 32).ToArray(),
            Guid.NewGuid(),
            now,
            now.AddHours(1),
            []));
    }

    [Fact]
    public void Invitation_CannotBeUsedTwiceOrAfterRevocation()
    {
        var now = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var invitation = new Invitation(
            Guid.NewGuid(),
            Enumerable.Repeat((byte)0x5a, 32).ToArray(),
            Guid.NewGuid(),
            now,
            now.AddHours(24),
            [Guid.NewGuid()]);

        invitation.MarkUsed(now.AddMinutes(1));
        Assert.False(invitation.IsActive(now.AddMinutes(2)));
        Assert.Throws<InvalidOperationException>(() => invitation.MarkUsed(now.AddMinutes(2)));

        var revoked = new Invitation(
            Guid.NewGuid(),
            Enumerable.Repeat((byte)0xa5, 32).ToArray(),
            Guid.NewGuid(),
            now,
            now.AddHours(24),
            [Guid.NewGuid()]);
        revoked.Revoke(now);
        Assert.False(revoked.IsActive(now.AddMinutes(1)));
    }

    [Fact]
    public void ReportAndResultRequireSurveyId()
    {
        var now = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new Report(Guid.Empty, Guid.NewGuid(), "Report", now));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new Result(Guid.Empty, Guid.NewGuid(), "Result", "Content", now));
    }
}
