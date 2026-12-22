using Meldeplattform.Application.Persistence;
using Meldeplattform.Domain;
using Microsoft.EntityFrameworkCore;

namespace Meldeplattform.Infrastructure.Persistence.Repositories;

public sealed class UploadedFileRepository : IUploadedFileRepository
{
    private readonly ApplicationDbContext _dbContext;

    public UploadedFileRepository(ApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<UploadedFile?> FindAccessibleAsync(
        Guid fileId,
        Guid ownerUserId,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.UploadedFiles
            .AsNoTracking()
            .Where(file =>
                file.Id == fileId
                && file.Report!.OwnerUserId == ownerUserId
                && (file.Report.ExpiresAtUtc == null || file.Report.ExpiresAtUtc > nowUtc)
                && file.Report.Status != ReportStatus.Expired)
            .SingleOrDefaultAsync(cancellationToken);
    }

    public void Add(UploadedFile uploadedFile)
    {
        _dbContext.UploadedFiles.Add(uploadedFile);
    }
}
