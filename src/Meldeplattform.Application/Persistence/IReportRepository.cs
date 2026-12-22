using Meldeplattform.Domain;

namespace Meldeplattform.Application.Persistence;

public interface IReportRepository
{
    Task<Report?> FindOwnedAsync(
        Guid reportId,
        Guid ownerUserId,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Report>> ListOwnedAsync(
        Guid ownerUserId,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default);

    void Add(Report report);
}
