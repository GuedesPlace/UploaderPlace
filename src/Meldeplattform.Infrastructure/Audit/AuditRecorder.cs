using System.Text.Json;
using Meldeplattform.Application.Audit;
using Meldeplattform.Application.Persistence;
using Meldeplattform.Domain;

namespace Meldeplattform.Infrastructure.Audit;

public sealed class AuditRecorder(
    IAuditEventRepository auditEventRepository,
    IUnitOfWork unitOfWork) : IAuditRecorder
{
    private static readonly HashSet<string> AllowedContextKeys = new(StringComparer.Ordinal)
    {
        "count",
        "role",
        "status",
        "survey_id",
        "survey_status",
        "file_count",
        "reason_code",
        "purged_count",
        "retry_count"
    };

    private static readonly HashSet<string> ForbiddenContextKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "password",
        "secret",
        "token",
        "totp",
        "challenge",
        "credential",
        "phone",
        "email",
        "filename",
        "file_name",
        "content",
        "data",
        "ip_address"
    };

    public async Task RecordAsync(AuditRecord record, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var safeContext = new SortedDictionary<string, string>(StringComparer.Ordinal);
        if (record.Context is not null)
        {
            foreach (var (key, value) in record.Context)
            {
                if (!AllowedContextKeys.Contains(key) ||
                    ForbiddenContextKeys.Contains(key))
                {
                    continue;
                }

                var safeValue = string.IsNullOrWhiteSpace(value)
                    ? null
                    : value.Trim();
                if (safeValue is not null)
                {
                    safeContext[key] = safeValue.Length <= 128
                        ? safeValue
                        : safeValue[..128];
                }
            }
        }

        var redactedContextJson = safeContext.Count == 0
            ? null
            : JsonSerializer.Serialize(safeContext);
        var auditEvent = new AuditEvent(
            DateTimeOffset.UtcNow,
            record.ActorUserId,
            record.Action,
            record.ResourceType,
            record.ResourceId,
            record.Outcome,
            record.CorrelationId ?? Guid.NewGuid(),
            redactedContextJson);
        auditEventRepository.Add(auditEvent);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
