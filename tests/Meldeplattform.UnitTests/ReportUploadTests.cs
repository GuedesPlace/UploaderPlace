using Meldeplattform.Domain;

namespace Meldeplattform.UnitTests;

public sealed class ReportUploadTests
{
    [Fact]
    public void Report_FirstUploadSetsSixCalendarMonthExpiry()
    {
        var uploadedAt = new DateTimeOffset(2026, 1, 31, 12, 0, 0, TimeSpan.Zero);
        var report = new Report(Guid.NewGuid(), Guid.NewGuid(), "Meldung", uploadedAt);

        report.MarkUploaded(uploadedAt);

        Assert.Equal(new DateTimeOffset(2026, 7, 31, 12, 0, 0, TimeSpan.Zero),
            report.ExpiresAtUtc);
        Assert.Equal(ReportStatus.Uploaded, report.Status);
    }

    [Fact]
    public void Report_AdditionalUploadKeepsOriginalExpiry()
    {
        var uploadedAt = new DateTimeOffset(2026, 1, 31, 12, 0, 0, TimeSpan.Zero);
        var report = new Report(Guid.NewGuid(), Guid.NewGuid(), "Meldung", uploadedAt);
        report.MarkUploaded(uploadedAt);
        var originalExpiry = report.ExpiresAtUtc;

        report.MarkUploaded(uploadedAt.AddMonths(1));

        Assert.Equal(originalExpiry, report.ExpiresAtUtc);
    }

    [Fact]
    public void UploadedFile_StatusTransitionsOnlyFromQuarantineToStored()
    {
        var now = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var file = new UploadedFile(
            Guid.NewGuid(),
            "beleg.pdf",
            Guid.NewGuid().ToString("N"),
            100,
            "application/pdf",
            now);

        file.MarkQuarantined();
        file.MarkStored(
            "application/pdf",
            new string('a', 64),
            now.AddMinutes(1));

        Assert.Equal(FileStorageStatus.Stored, file.StorageStatus);
        Assert.Equal("application/pdf", file.ValidatedMediaType);
        Assert.NotNull(file.ScanCompletedAtUtc);
        Assert.Throws<InvalidOperationException>(() => file.MarkStored(
            "application/pdf",
            new string('b', 64),
            now.AddMinutes(2)));
    }

    [Fact]
    public void UploadedFile_RejectedCanBeDeleted()
    {
        var now = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var file = new UploadedFile(
            Guid.NewGuid(),
            "bad.pdf",
            Guid.NewGuid().ToString("N"),
            100,
            "application/pdf",
            now);

        file.MarkQuarantined();
        file.MarkRejected(now.AddMinutes(1));
        file.MarkPendingDelete(now.AddHours(24));
        file.MarkDeleted();

        Assert.Equal(FileStorageStatus.Deleted, file.StorageStatus);
        Assert.NotNull(file.DeletedAtUtc);
    }

    [Fact]
    public void UploadedFile_RepeatedPendingDeleteAndDeleteIsIdempotent()
    {
        var now = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var file = new UploadedFile(
            Guid.NewGuid(),
            "beleg.pdf",
            Guid.NewGuid().ToString("N"),
            100,
            "application/pdf",
            now);

        file.MarkQuarantined();
        file.MarkStored(
            "application/pdf",
            new string('c', 64),
            now);
        file.MarkPendingDelete(now.AddDays(1));
        var deletedAt = file.DeletedAtUtc;
        file.MarkPendingDelete(now.AddDays(2));
        file.MarkDeleted();
        file.MarkDeleted();

        Assert.Equal(FileStorageStatus.Deleted, file.StorageStatus);
        Assert.Equal(deletedAt, file.DeletedAtUtc);
    }
}
