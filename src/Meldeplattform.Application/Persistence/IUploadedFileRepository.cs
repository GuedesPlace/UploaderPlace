using Meldeplattform.Domain;

namespace Meldeplattform.Application.Persistence;

public interface IUploadedFileRepository
{
    Task<UploadedFile?> FindAccessibleAsync(
        Guid fileId,
        Guid ownerUserId,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default);

    void Add(UploadedFile uploadedFile);
}
