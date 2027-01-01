using Meldeplattform.Application.Retention;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Meldeplattform.Infrastructure.Retention;

public sealed class RetentionPurgeHostedService(
    IServiceScopeFactory scopeFactory,
    ILogger<RetentionPurgeHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var purgeService = scope.ServiceProvider.GetRequiredService<IRetentionPurgeService>();
                var result = await purgeService.PurgeExpiredAsync(
                    batchSize: 100,
                    stoppingToken);

                if (result.ReportsClaimed > 0)
                {
                    logger.LogInformation(
                        "Retention purge batch claimed {ReportsClaimed}, purged {ReportsPurged}, deleted {FilesDeleted}, missing {MissingFiles}, failures {Failures}, retries {RetryCount}.",
                        result.ReportsClaimed,
                        result.ReportsPurged,
                        result.FilesDeleted,
                        result.MissingFiles,
                        result.Failures,
                        result.RetryCount);
                }

                if (result.Failures > 0)
                {
                    logger.LogWarning(
                        "Retention purge reported {Failures} failures in the latest batch.",
                        result.Failures);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(
                    "Retention purge worker failed. Error type: {ErrorType}.",
                    exception.GetType().Name);
            }

            await Task.Delay(TimeSpan.FromHours(1), stoppingToken);
        }
    }
}
