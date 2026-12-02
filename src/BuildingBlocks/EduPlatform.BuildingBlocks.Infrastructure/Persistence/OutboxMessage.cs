using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EduPlatform.BuildingBlocks.Infrastructure.Persistence;

public sealed class OutboxMessage
{
    public const int MaxAttempts = 5;

    private OutboxMessage(Guid id, string type, string payload, DateTimeOffset occurredAt)
    {
        Id = id;
        Type = type;
        Payload = payload;
        OccurredAt = occurredAt;
    }

    private OutboxMessage() { }

    public Guid Id { get; private set; }

    public string Type { get; private set; } = string.Empty;

    public string Payload { get; private set; } = string.Empty;

    public DateTimeOffset OccurredAt { get; private set; }

    public DateTimeOffset? ProcessedAt { get; private set; }

    public int Attempts { get; private set; }

    public string? Error { get; private set; }

    public bool IsAbandoned => Attempts >= MaxAttempts && ProcessedAt is null;

    public static OutboxMessage Create(string type, string payload) =>
        new(Guid.CreateVersion7(), type, payload, DateTimeOffset.UtcNow);

    public void MarkProcessed()
    {
        ProcessedAt = DateTimeOffset.UtcNow;
        Error = null;
    }

    public void MarkFailed(string error)
    {
        Attempts++;
        Error = error.Length > 1000 ? error[..1000] : error;
    }
}

public sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("outbox_messages");
        builder.HasKey(message => message.Id);

        builder.Property(message => message.Type).HasMaxLength(100).IsRequired();
        builder.Property(message => message.Payload).HasColumnType("jsonb").IsRequired();
        builder.Property(message => message.OccurredAt).IsRequired();
        builder.Property(message => message.ProcessedAt);
        builder.Property(message => message.Attempts).IsRequired();
        builder.Property(message => message.Error).HasMaxLength(1000);

        builder.Ignore(message => message.IsAbandoned);

        builder.HasIndex(message => new { message.ProcessedAt, message.OccurredAt });
    }
}
