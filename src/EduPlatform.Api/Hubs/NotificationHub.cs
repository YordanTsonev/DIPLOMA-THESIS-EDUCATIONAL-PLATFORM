using System.Security.Claims;
using EduPlatform.Modules.Notifications.Application.Abstractions;
using EduPlatform.Modules.Notifications.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.IdentityModel.JsonWebTokens;

namespace EduPlatform.Api.Hubs;

[Authorize]
internal sealed class NotificationHub : Hub;

internal sealed class SubjectUserIdProvider : IUserIdProvider
{
    public string? GetUserId(HubConnectionContext connection)
    {
        ArgumentNullException.ThrowIfNull(connection);

        var user = connection.User;

        return user?.FindFirst(JwtRegisteredClaimNames.Sub)?.Value
            ?? user?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
    }
}

internal sealed class SignalRNotificationRealtime(IHubContext<NotificationHub> hub) : INotificationRealtime
{
    public Task PushAsync(
        Guid recipientUserId,
        NotificationDto notification,
        CancellationToken cancellationToken = default) =>
        hub.Clients
            .User(recipientUserId.ToString())
            .SendAsync("notification", notification, cancellationToken);
}
