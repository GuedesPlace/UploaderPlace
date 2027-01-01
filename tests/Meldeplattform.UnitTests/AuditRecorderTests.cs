using Meldeplattform.Application.Audit;
using Meldeplattform.Application.Persistence;
using Meldeplattform.Domain;
using Meldeplattform.Infrastructure.Audit;

namespace Meldeplattform.UnitTests;

public sealed class AuditRecorderTests
{
    [Fact]
    public async Task RecordAsync_RedactsForbiddenAndUnknownContext()
    {
        var repository = new RecordingAuditRepository();
        var recorder = new AuditRecorder(repository);

        await recorder.RecordAsync(new AuditRecord(
            Guid.NewGuid(),
            AuditActions.Login,
            "Account",
            "target-id",
            "Succeeded",
            new Dictionary<string, string?>
            {
                ["password"] = "SecretPassword",
                ["token"] = "SecretToken",
                ["totp"] = "123456",
                ["email"] = "person@example.invalid",
                ["file_name"] = "private.pdf",
                ["status"] = "Succeeded",
                ["unknown"] = "must-not-leak"
            }));

        Assert.NotNull(repository.Event);
        Assert.Equal("Succeeded", repository.Event.Outcome);
        Assert.Contains("\"status\":\"Succeeded\"", repository.Event.RedactedContextJson);
        Assert.DoesNotContain("SecretPassword", repository.Event.RedactedContextJson);
        Assert.DoesNotContain("SecretToken", repository.Event.RedactedContextJson);
        Assert.DoesNotContain("123456", repository.Event.RedactedContextJson);
        Assert.DoesNotContain("person@example.invalid", repository.Event.RedactedContextJson);
        Assert.DoesNotContain("private.pdf", repository.Event.RedactedContextJson);
        Assert.DoesNotContain("unknown", repository.Event.RedactedContextJson);
    }

    [Fact]
    public async Task RecordAsync_UsesUtcAndProvidedCorrelationId()
    {
        var repository = new RecordingAuditRepository();
        var recorder = new AuditRecorder(repository);
        var correlationId = Guid.NewGuid();

        await recorder.RecordAsync(new AuditRecord(
            null,
            AuditActions.RetentionPurged,
            "Retention",
            null,
            "Succeeded",
            new Dictionary<string, string?> { ["purged_count"] = "4" },
            correlationId));

        Assert.NotNull(repository.Event);
        Assert.Equal(correlationId, repository.Event!.CorrelationId);
        Assert.Equal(TimeSpan.Zero, repository.Event!.OccurredAtUtc.Offset);
    }

    private sealed class RecordingAuditRepository : IAuditEventRepository
    {
        public AuditEvent? Event { get; private set; }

        public void Add(AuditEvent auditEvent)
        {
            Event = auditEvent;
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            return Task.CompletedTask;
        }
    }
}
