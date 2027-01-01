using Meldeplattform.Domain;

namespace Meldeplattform.UnitTests;

public sealed class ResultWorkflowTests
{
    [Fact]
    public void Result_AllowsOnlyForwardWorkflowAndWithdraw()
    {
        var now = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var result = new Result(Guid.NewGuid(), Guid.NewGuid(), "Summary", "Plain result content", now);

        Assert.Equal(ResultStatus.Draft, result.Status);
        result.MarkReadyForPublication(now.AddMinutes(1));
        result.Publish(now.AddMinutes(2));
        Assert.Equal(ResultStatus.Published, result.Status);

        result.Withdraw(now.AddMinutes(3), "Inhalt wurde korrigiert.");
        Assert.Equal(ResultStatus.Withdrawn, result.Status);
        Assert.Throws<InvalidOperationException>(() => result.Publish(now.AddMinutes(4)));
    }

    [Fact]
    public void Result_CannotBeEditedAfterPublicationOrWithdrawal()
    {
        var now = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var actorId = Guid.NewGuid();
        var result = new Result(Guid.NewGuid(), actorId, "Summary", "Content", now);
        result.MarkReadyForPublication(now);
        result.Publish(now);

        Assert.Throws<InvalidOperationException>(() =>
            result.Update("Changed", "Changed content", actorId, now.AddMinutes(1)));

        result.Withdraw(now.AddMinutes(2), "Inhalt wurde korrigiert.");
        Assert.Throws<InvalidOperationException>(() =>
            result.Update("Changed", "Changed content", actorId, now.AddMinutes(3)));
    }

    [Fact]
    public void Result_ValidatesTitleAndContentLimits()
    {
        var now = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

        Assert.Throws<ArgumentException>(() =>
            new Result(Guid.NewGuid(), Guid.NewGuid(), " ", "Content", now));
        Assert.Throws<ArgumentException>(() =>
            new Result(Guid.NewGuid(), Guid.NewGuid(), new string('x', 256), "Content", now));
        Assert.Throws<ArgumentException>(() =>
            new Result(Guid.NewGuid(), Guid.NewGuid(), "Title", new string('x', 100_001), now));
    }

    [Fact]
    public void Result_RequiresWithdrawReasonWithinLimit()
    {
        var now = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var result = new Result(Guid.NewGuid(), Guid.NewGuid(), "Summary", "Content", now);
        result.MarkReadyForPublication(now.AddMinutes(1));
        result.Publish(now.AddMinutes(2));

        Assert.Throws<ArgumentException>(() => result.Withdraw(now.AddMinutes(3), " "));
        Assert.Throws<ArgumentException>(() => result.Withdraw(now.AddMinutes(3), new string('r', 2_001)));
    }
}
