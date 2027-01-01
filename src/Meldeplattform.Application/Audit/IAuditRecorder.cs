namespace Meldeplattform.Application.Audit;

public interface IAuditRecorder
{
    Task RecordAsync(AuditRecord record, CancellationToken cancellationToken = default);
}
