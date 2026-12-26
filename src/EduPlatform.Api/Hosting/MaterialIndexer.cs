using EduPlatform.BuildingBlocks.Application.Messaging;
using EduPlatform.Modules.Intelligence.Application.UseCases;

namespace EduPlatform.Api.Hosting;

internal sealed partial class MaterialIndexer(
    IServiceScopeFactory scopes,
    ILogger<MaterialIndexer> logger) : BackgroundService
{
    private const int EmbedBatchSize = 16;

    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);

        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var dispatcher = scope.ServiceProvider.GetRequiredService<IDispatcher>();

                var chunks = await dispatcher
                    .SendAsync(new IndexNewMaterialsCommand(), stoppingToken)
                    .ConfigureAwait(false);

                if (chunks > 0)
                {
                    Indexed(logger, chunks);
                }

                var pruned = await dispatcher
                    .SendAsync(new PruneDeletedMaterialsCommand(), stoppingToken)
                    .ConfigureAwait(false);

                if (pruned > 0)
                {
                    Pruned(logger, pruned);
                }

                var embedded = await dispatcher
                    .SendAsync(new EmbedPendingChunksCommand(EmbedBatchSize), stoppingToken)
                    .ConfigureAwait(false);

                if (embedded > 0)
                {
                    Embedded(logger, embedded);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                Failed(logger, exception);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Indexed {Count} new material chunks")]
    private static partial void Indexed(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Information, Message = "Embedded {Count} material chunks")]
    private static partial void Embedded(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Information, Message = "Removed data for {Count} deleted materials")]
    private static partial void Pruned(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "Indexing materials failed")]
    private static partial void Failed(ILogger logger, Exception exception);
}
