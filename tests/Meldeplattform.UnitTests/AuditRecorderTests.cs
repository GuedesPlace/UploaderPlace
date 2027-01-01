using Meldeplattform.Application.Audit;
using Meldeplattform.Application.Persistence;
using Meldeplattform.Domain;
using Meldeplattform.Infrastructure.Audit;
using System.Text.Json;

namespace Meldeplattform.UnitTests;

public sealed class AuditRecorderTests
{
    [Fact]
    public async Task RecordAsync_RedactsForbiddenAndUnknownContext()
    {
        var repository = new RecordingAuditRepository();
        var unitOfWork = new RecordingUnitOfWork();
        var recorder = new AuditRecorder(repository, unitOfWork);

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
        Assert.NotNull(repository.Event.RedactedContextJson);
        using var document = JsonDocument.Parse(repository.Event.RedactedContextJson!);
        var root = document.RootElement;
        Assert.Equal(JsonValueKind.Object, root.ValueKind);
        Assert.Single(root.EnumerateObject());
        Assert.Equal("Succeeded", root.GetProperty("status").GetString());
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
        var unitOfWork = new RecordingUnitOfWork();
        var recorder = new AuditRecorder(repository, unitOfWork);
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
        Assert.Equal(1, unitOfWork.SaveChangesCallCount);
    }

    [Fact]
    public async Task RecordAsync_TruncatesContextValuesTo128Characters()
    {
        var repository = new RecordingAuditRepository();
        var unitOfWork = new RecordingUnitOfWork();
        var recorder = new AuditRecorder(repository, unitOfWork);
        var longStatus = new string('A', 200);

        await recorder.RecordAsync(new AuditRecord(
            Guid.NewGuid(),
            AuditActions.SettingsChanged,
            "Settings",
            "settings-id",
            "Succeeded",
            new Dictionary<string, string?> { ["status"] = longStatus }));

        Assert.NotNull(repository.Event?.RedactedContextJson);
        using var document = JsonDocument.Parse(repository.Event!.RedactedContextJson!);
        var value = document.RootElement.GetProperty("status").GetString();
        Assert.NotNull(value);
        Assert.Equal(128, value!.Length);
    }

    private sealed class RecordingAuditRepository : IAuditEventRepository
    {
        public AuditEvent? Event { get; private set; }

        public void Add(AuditEvent auditEvent)
        {
            Event = auditEvent;
        }

    }

    private sealed class RecordingUnitOfWork : IUnitOfWork
    {
        public int SaveChangesCallCount { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveChangesCallCount++;
            return Task.FromResult(1);
        }
    }
}
