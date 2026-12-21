using Meldeplattform.Domain;

namespace Meldeplattform.Application.Persistence;

public interface IAuditEventRepository
{
    void Add(AuditEvent auditEvent);
}
