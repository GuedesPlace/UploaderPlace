using Meldeplattform.Application.Persistence;
using Meldeplattform.Domain;
using Microsoft.EntityFrameworkCore;

namespace Meldeplattform.Infrastructure.Persistence.Repositories;

public sealed class ResultRepository : IResultRepository
{
    private readonly ApplicationDbContext _dbContext;

    public ResultRepository(ApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<Result?> FindPublishedForRecipientAsync(
        Guid resultId,
        Guid recipientUserId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.Results
            .AsNoTracking()
            .Where(result =>
                result.Id == resultId
                && result.Status == ResultStatus.Published
                && result.Recipients.Any(recipient => recipient.UserId == recipientUserId))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public void Add(Result result)
    {
        _dbContext.Results.Add(result);
    }
}
