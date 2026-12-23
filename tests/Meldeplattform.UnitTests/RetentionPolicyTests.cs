using Meldeplattform.Domain;

namespace Meldeplattform.UnitTests;

public sealed class RetentionPolicyTests
{
    [Fact]
    public void CalculateExpiresAtUtc_AddsSixCalendarMonths()
    {
        var uploadedAt = new DateTimeOffset(2026, 10, 31, 12, 0, 0, TimeSpan.Zero);

        var expiresAt = RetentionPolicy.CalculateExpiresAtUtc(uploadedAt);

        Assert.Equal(new DateTimeOffset(2027, 4, 30, 12, 0, 0, TimeSpan.Zero), expiresAt);
    }

    [Fact]
    public void IsExpired_RejectsBoundaryAndExpiredValues()
    {
        var boundary = new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);

        Assert.True(RetentionPolicy.IsExpired(boundary, boundary));
        Assert.True(RetentionPolicy.IsExpired(boundary.AddTicks(-1), boundary));
        Assert.False(RetentionPolicy.IsExpired(boundary.AddTicks(1), boundary));
    }

    [Fact]
    public void Report_DoesNotExtendExpiryWhenStatusChanges()
    {
        var ownerId = Guid.NewGuid();
        var surveyId = Guid.NewGuid();
        var report = new Report(surveyId, ownerId, "Testmeldung", new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        var uploadedAt = new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero);

        report.MarkUploaded(uploadedAt);
        var expiresAt = report.ExpiresAtUtc;

        report.MarkExpired(uploadedAt.AddMonths(7));

        Assert.Equal(expiresAt, report.ExpiresAtUtc);
        Assert.Equal(ReportStatus.Expired, report.Status);
    }
}
