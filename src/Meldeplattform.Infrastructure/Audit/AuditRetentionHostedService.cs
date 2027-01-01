using Meldeplattform.Application.Audit;
using Meldeplattform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection;

namespace Meldeplattform.Infrastructure.Audit;

public sealed class AuditRetentionHostedService(
    IServiceScopeFactory scopeFactory,
    ILogger<AuditRetentionHostedService> logger) : BackgroundService
{
    public const int RetentionMonths = 36;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await PurgeAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(
                    "Audit retention purge failed. Error type: {ErrorType}.",
                    exception.GetType().Name);
            }

            try
            {
                await Task.Delay(TimeSpan.FromHours(24), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    private async Task PurgeAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var recorder = scope.ServiceProvider.GetRequiredService<IAuditRecorder>();
        var cutoff = DateTimeOffset.UtcNow.AddMonths(-RetentionMonths);

        var oldEvents = await dbContext.AuditEvents
            .Where(item => item.OccurredAtUtc < cutoff)
            .OrderBy(item => item.OccurredAtUtc)
            .Take(10_000)
            .ToListAsync(cancellationToken);
        if (oldEvents.Count == 0)
        {
            return;
        }

        var oldEventIds = oldEvents.Select(item => item.Id).ToArray();
        await dbContext.AuditEvents
            .Where(item => oldEventIds.Contains(item.Id))
            .ExecuteDeleteAsync(cancellationToken);
        await recorder.RecordAsync(
            new AuditRecord(
                null,
                AuditActions.AuditRetentionPurged,
                "Audit",
                null,
                "Succeeded",
                new Dictionary<string, string?> { ["purged_count"] = oldEvents.Count.ToString() }),
            cancellationToken);

        logger.LogInformation("Audit retention purge removed {Count} events.", oldEvents.Count);
    }
}
