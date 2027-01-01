using Meldeplattform.Application.Persistence;
using Meldeplattform.Domain;

namespace Meldeplattform.Infrastructure.Persistence.Repositories;

public sealed class AuditEventRepository : IAuditEventRepository
{
    private readonly ApplicationDbContext _dbContext;

    public AuditEventRepository(ApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public void Add(AuditEvent auditEvent)
    {
        _dbContext.AuditEvents.Add(auditEvent);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        return _dbContext.SaveChangesAsync(cancellationToken);
    }
}
