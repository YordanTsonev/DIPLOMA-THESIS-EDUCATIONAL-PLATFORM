using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace EduPlatform.BuildingBlocks.Infrastructure.Persistence;

public sealed record NotificationOutboxPayload(
    Guid RecipientUserId,
    string Kind,
    string Title,
    string? Body,
    string? Link);

public static class OutboxDrain
{
    public const string NotificationType = "notification";

    public static void EnqueueNotification(this ModuleDbContext dbContext, NotificationOutboxPayload payload)
    {
        ArgumentNullException.ThrowIfNull(dbContext);

        dbContext.Set<OutboxMessage>().Add(
            OutboxMessage.Create(NotificationType, JsonSerializer.Serialize(payload)));
    }

    public static async Task DiscardNotificationsAsync(
        ModuleDbContext dbContext,
        string link,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dbContext);

        var pending = await dbContext.Set<OutboxMessage>()
            .Where(message => message.ProcessedAt == null && message.Type == NotificationType)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var stale = pending
            .Where(message =>
                JsonSerializer.Deserialize<NotificationOutboxPayload>(message.Payload)?.Link == link)
            .ToList();

        if (stale.Count > 0)
        {
            dbContext.Set<OutboxMessage>().RemoveRange(stale);
        }
    }

    public static async Task<int> DrainAsync(
        ModuleDbContext dbContext,
        Func<NotificationOutboxPayload, CancellationToken, Task> send,
        int batchSize,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(send);

        var pending = await dbContext.Set<OutboxMessage>()
            .Where(message => message.ProcessedAt == null && message.Attempts < OutboxMessage.MaxAttempts)
            .OrderBy(message => message.OccurredAt)
            .Take(batchSize)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        if (pending.Count == 0)
        {
            return 0;
        }

        var sent = 0;

        foreach (var message in pending)
        {
            try
            {
                if (message.Type == NotificationType)
                {
                    var payload = JsonSerializer.Deserialize<NotificationOutboxPayload>(message.Payload)
                        ?? throw new InvalidOperationException("The payload could not be read.");

                    await send(payload, cancellationToken).ConfigureAwait(false);
                }

                message.MarkProcessed();
                sent++;
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                message.MarkFailed(exception.Message);
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return sent;
    }
}
