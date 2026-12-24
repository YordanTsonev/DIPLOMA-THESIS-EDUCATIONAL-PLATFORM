using EduPlatform.BuildingBlocks.Domain;

namespace EduPlatform.Modules.Identity.Domain;

public sealed class AccessKey : Entity
{
    public const int MaxNameLength = 60;

    private AccessKey(Guid userId, string name, string keyHash, DateTimeOffset expiresAt)
        : base(Guid.CreateVersion7())
    {
        UserId = userId;
        Name = name;
        KeyHash = keyHash;
        ExpiresAt = expiresAt;
        CreatedAt = DateTimeOffset.UtcNow;
    }

    private AccessKey() { }

    public Guid UserId { get; private init; }

    public string Name { get; private init; } = null!;

    public string KeyHash { get; private init; } = null!;

    public DateTimeOffset CreatedAt { get; private init; }

    public DateTimeOffset ExpiresAt { get; private init; }

    public DateTimeOffset? LastUsedAt { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public bool IsRevoked => RevokedAt is not null;

    public static AccessKey Issue(Guid userId, string? name, string keyHash, DateTimeOffset expiresAt)
    {
        if (userId == Guid.Empty)
        {
            throw new DomainException("The owner of an access key is required.");
        }

        if (string.IsNullOrWhiteSpace(keyHash))
        {
            throw new DomainException("An access key hash is required.");
        }

        var trimmed = name?.Trim();

        if (string.IsNullOrEmpty(trimmed))
        {
            throw new DomainException("An access key needs a name.");
        }

        if (trimmed.Length > MaxNameLength)
        {
            throw new DomainException($"An access key name must not exceed {MaxNameLength} characters.");
        }

        return new AccessKey(userId, trimmed, keyHash, expiresAt);
    }

    public bool HasExpired(DateTimeOffset now) => now >= ExpiresAt;

    public bool IsUsable(DateTimeOffset now) => !IsRevoked && !HasExpired(now);

    public void Revoke()
    {
        RevokedAt ??= DateTimeOffset.UtcNow;
    }

    public void MarkUsed(DateTimeOffset now) => LastUsedAt = now;
}
