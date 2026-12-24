using Meldeplattform.Application.Files;
using Meldeplattform.Domain;
using Meldeplattform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Meldeplattform.Infrastructure.Files;

public sealed class QuarantineCleanupService(
    IServiceScopeFactory scopeFactory,
    ILogger<QuarantineCleanupService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await CleanupAsync(stoppingToken);
            await Task.Delay(TimeSpan.FromHours(1), stoppingToken);
        }
    }

    private async Task CleanupAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var storage = scope.ServiceProvider.GetRequiredService<IFileStorage>();
            var cutoff = DateTimeOffset.UtcNow.AddHours(-24);

            var expiredFiles = await dbContext.UploadedFiles
                .Where(file =>
                    file.UploadedAtUtc <= cutoff &&
                    (file.StorageStatus == FileStorageStatus.PendingQuarantine ||
                     file.StorageStatus == FileStorageStatus.Quarantined ||
                     file.StorageStatus == FileStorageStatus.Rejected ||
                     file.StorageStatus == FileStorageStatus.PendingDelete))
                .ToListAsync(cancellationToken);

            foreach (var file in expiredFiles)
            {
                await storage.DeleteAsync(file.StorageKey, cancellationToken);
                file.MarkDeleted();
            }

            foreach (var key in await storage.ListExpiredQuarantineKeysAsync(cutoff, cancellationToken))
            {
                await storage.DeleteAsync(key, cancellationToken);
            }

            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Quarantine cleanup failed.");
        }
    }
}
