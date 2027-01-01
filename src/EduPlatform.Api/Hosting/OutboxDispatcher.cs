using EduPlatform.BuildingBlocks.Infrastructure.Persistence;
using EduPlatform.Modules.Communication.Infrastructure.Persistence;
using EduPlatform.Modules.Gradebook.Infrastructure.Persistence;
using EduPlatform.Modules.Homework.Infrastructure.Persistence;
using EduPlatform.Modules.Notifications.Contracts;

namespace EduPlatform.Api.Hosting;

internal sealed partial class OutboxDispatcher(
    IServiceScopeFactory scopes,
    ILogger<OutboxDispatcher> logger) : BackgroundService
{
    private const int BatchSize = 100;

    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(10);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);

        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();

                var notifications = scope.ServiceProvider.GetRequiredService<INotificationWriter>();

                Task Send(NotificationOutboxPayload payload, CancellationToken cancellationToken) =>
                    notifications.SendAsync(
                        payload.RecipientUserId,
                        payload.Kind,
                        payload.Title,
                        payload.Body,
                        payload.Link,
                        cancellationToken);

                var sent = await OutboxDrain.DrainAsync(
                        scope.ServiceProvider.GetRequiredService<GradebookDbContext>(),
                        Send,
                        BatchSize,
                        stoppingToken)
                    .ConfigureAwait(false);

                sent += await OutboxDrain.DrainAsync(
                        scope.ServiceProvider.GetRequiredService<HomeworkDbContext>(),
                        Send,
                        BatchSize,
                        stoppingToken)
                    .ConfigureAwait(false);

                sent += await OutboxDrain.DrainAsync(
                        scope.ServiceProvider.GetRequiredService<CommunicationDbContext>(),
                        Send,
                        BatchSize,
                        stoppingToken)
                    .ConfigureAwait(false);

                if (sent > 0)
                {
                    Dispatched(logger, sent);
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception exception)
            {
                Failed(logger, exception);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Dispatched {Count} outbox messages")]
    private static partial void Dispatched(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "Draining the outbox failed")]
    private static partial void Failed(ILogger logger, Exception exception);
}
