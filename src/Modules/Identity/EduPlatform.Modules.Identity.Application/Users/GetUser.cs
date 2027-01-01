using EduPlatform.BuildingBlocks.Application.Messaging;
using EduPlatform.BuildingBlocks.Domain;
using EduPlatform.Modules.Identity.Application.Abstractions;
using EduPlatform.Modules.Identity.Contracts;

namespace EduPlatform.Modules.Identity.Application.Users;

public sealed record GetUserQuery(Guid UserId) : IQuery<UserDto>;

internal sealed class GetUserHandler(IUserReadStore users) : IQueryHandler<GetUserQuery, UserDto>
{
    public async Task<UserDto> HandleAsync(GetUserQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        return await users.FindByIdAsync(query.UserId, cancellationToken).ConfigureAwait(false)
            ?? throw new DomainException("User not found.");
    }
}
