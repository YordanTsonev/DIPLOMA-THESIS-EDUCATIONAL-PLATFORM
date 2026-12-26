using EduPlatform.Modules.Identity.Application.Abstractions;
using EduPlatform.Modules.Identity.Domain;

namespace EduPlatform.Api.IntegrationTests;

/// <summary>
/// Answers the few questions the access key authentication handler asks, from memory.
/// Everything else throws, so a test that strays outside that surface fails loudly
/// instead of quietly passing against a stub.
/// </summary>
internal sealed class FakeUserRepository(User? user, AccessKey? key) : IUserRepository
{
    public bool Saved { get; private set; }

    public static FakeUserRepository Empty() => new(null, null);

    public Task<AccessKey?> FindAccessKeyByHashAsync(string keyHash, CancellationToken cancellationToken = default) =>
        Task.FromResult(key is not null && key.KeyHash == keyHash ? key : null);

    public Task<User?> FindByIdAsync(Guid userId, CancellationToken cancellationToken = default) =>
        Task.FromResult(user is not null && user.Id == userId ? user : null);

    public Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        Saved = true;
        return Task.CompletedTask;
    }

    public Task<User?> FindByEmailAsync(Email email, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<User?> FindByRefreshTokenHashAsync(string tokenHash, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<User?> FindBySecurityTokenHashAsync(
        UserTokenPurpose purpose,
        string tokenHash,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<bool> EmailExistsAsync(Email email, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<AccessKey?> FindAccessKeyAsync(Guid keyId, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<IReadOnlyList<AccessKey>> ListAccessKeysAsync(
        Guid userId,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public void AddAccessKey(AccessKey key) => throw new NotSupportedException();

    public void Add(User user) => throw new NotSupportedException();
}
