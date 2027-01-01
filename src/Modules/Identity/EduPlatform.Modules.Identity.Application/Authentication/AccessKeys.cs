using System.Security.Cryptography;
using EduPlatform.BuildingBlocks.Application.Messaging;
using EduPlatform.BuildingBlocks.Domain;
using EduPlatform.Modules.Identity.Application.Abstractions;
using EduPlatform.Modules.Identity.Contracts;
using EduPlatform.Modules.Identity.Domain;

namespace EduPlatform.Modules.Identity.Application.Authentication;

public sealed record IssueAccessKeyCommand(Guid UserId, string Name) : ICommand<IssuedAccessKeyDto>;

internal sealed class IssueAccessKeyHandler(
    IUserRepository users,
    ITokenHasher tokenHasher) : ICommandHandler<IssueAccessKeyCommand, IssuedAccessKeyDto>
{
    public const string Prefix = "ep_";

    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(365);

    private const int MaxKeysPerUser = 5;

    public async Task<IssuedAccessKeyDto> HandleAsync(
        IssueAccessKeyCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var existing = await users.ListAccessKeysAsync(command.UserId, cancellationToken).ConfigureAwait(false);
        var now = DateTimeOffset.UtcNow;

        if (existing.Count(key => key.IsUsable(now)) >= MaxKeysPerUser)
        {
            throw new DomainException($"A user may hold at most {MaxKeysPerUser} access keys.");
        }

        var secret = Prefix + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));

        var key = AccessKey.Issue(command.UserId, command.Name, tokenHasher.Hash(secret), now.Add(Lifetime));

        users.AddAccessKey(key);
        await users.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new IssuedAccessKeyDto(key.Id, key.Name, secret, key.ExpiresAt);
    }
}

public sealed record ListAccessKeysQuery(Guid UserId) : IQuery<IReadOnlyList<AccessKeyDto>>;

internal sealed class ListAccessKeysHandler(IUserRepository users)
    : IQueryHandler<ListAccessKeysQuery, IReadOnlyList<AccessKeyDto>>
{
    public async Task<IReadOnlyList<AccessKeyDto>> HandleAsync(
        ListAccessKeysQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var keys = await users.ListAccessKeysAsync(query.UserId, cancellationToken).ConfigureAwait(false);

        return
        [
            .. keys.Select(key => new AccessKeyDto(
                key.Id, key.Name, key.CreatedAt, key.ExpiresAt, key.LastUsedAt, key.IsRevoked)),
        ];
    }
}

public sealed record RevokeAccessKeyCommand(Guid KeyId, Guid UserId) : ICommand;

internal sealed class RevokeAccessKeyHandler(IUserRepository users) : CommandHandler<RevokeAccessKeyCommand>
{
    protected override async Task HandleCoreAsync(
        RevokeAccessKeyCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var key = await users.FindAccessKeyAsync(command.KeyId, cancellationToken).ConfigureAwait(false)
            ?? throw new DomainException("Access key not found.");

        if (key.UserId != command.UserId)
        {
            throw new ForbiddenException("This access key is not yours.");
        }

        key.Revoke();
        await users.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
