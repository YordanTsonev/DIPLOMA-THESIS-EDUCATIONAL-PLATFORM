using EduPlatform.Api.Authorization;
using EduPlatform.BuildingBlocks.Application.Messaging;
using EduPlatform.Modules.Communication.Application.UseCases;
using EduPlatform.Modules.Communication.Contracts;
using EduPlatform.Modules.Communication.Domain;
using EduPlatform.Modules.Notifications.Contracts;
using EduPlatform.Modules.Identity.Application.Abstractions;

namespace EduPlatform.Api.Endpoints;

internal static class CommunicationEndpoints
{
    public static IEndpointRouteBuilder MapCommunicationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/announcements")
            .WithTags("Communication")
            .RequireAuthorization();

        group.MapGet("/", async (
                ICurrentUser currentUser,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
            {
                if (currentUser.UserId is not { } userId || currentUser.Role is not { } role)
                {
                    return Results.Unauthorized();
                }

                var announcements = await dispatcher.QueryAsync(
                    new ListAnnouncementsQuery(userId, role.ToString()),
                    cancellationToken);

                return Results.Ok(announcements);
            })
            .WithName("ListAnnouncements")
            .Produces<IReadOnlyList<AnnouncementDto>>();

        group.MapGet("/{announcementId:guid}", async (
                Guid announcementId,
                ICurrentUser currentUser,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
            {
                if (currentUser.UserId is not { } userId || currentUser.Role is not { } role)
                {
                    return Results.Unauthorized();
                }

                var announcement = await dispatcher.QueryAsync(
                    new GetAnnouncementQuery(announcementId, userId, role.ToString()),
                    cancellationToken);

                return Results.Ok(announcement);
            })
            .WithName("GetAnnouncement")
            .Produces<AnnouncementDto>();

        group.MapGet("/targets", async (
                ICurrentUser currentUser,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
            {
                if (currentUser.UserId is not { } userId || currentUser.Role is not { } role)
                {
                    return Results.Unauthorized();
                }

                var targets = await dispatcher.QueryAsync(
                    new ListAnnouncementTargetsQuery(userId, role.ToString()),
                    cancellationToken);

                return Results.Ok(targets);
            })
            .WithName("ListAnnouncementTargets")
            .Produces<AnnouncementTargetsDto>();

        group.MapPost("/", async (
                PublishAnnouncementRequest request,
                ICurrentUser currentUser,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
            {
                if (currentUser.UserId is not { } userId || currentUser.Role is not { } role)
                {
                    return Results.Unauthorized();
                }

                var announcement = await dispatcher.SendAsync(
                    new PublishAnnouncementCommand(
                        userId,
                        role.ToString(),
                        request.Audience,
                        request.SchoolClassId,
                        request.RecipientUserId,
                        request.Title,
                        request.Body),
                    cancellationToken);

                return Results.Created($"/api/v1/announcements/{announcement.Id}", announcement);
            })
            .WithName("PublishAnnouncement")
            .Produces<AnnouncementDto>(StatusCodes.Status201Created);

        group.MapPut("/{announcementId:guid}", async (
                Guid announcementId,
                EditAnnouncementRequest request,
                ICurrentUser currentUser,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
            {
                if (currentUser.UserId is not { } userId)
                {
                    return Results.Unauthorized();
                }

                var announcement = await dispatcher.SendAsync(
                    new EditAnnouncementCommand(announcementId, userId, request.Title, request.Body),
                    cancellationToken);

                return Results.Ok(announcement);
            })
            .RequireAuthorization(AuthorizationPolicies.TeacherOrAdmin)
            .WithName("EditAnnouncement")
            .Produces<AnnouncementDto>();

        group.MapGet("/{announcementId:guid}/replies", async (
                Guid announcementId,
                ICurrentUser currentUser,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
            {
                if (currentUser.UserId is not { } userId || currentUser.Role is not { } role)
                {
                    return Results.Unauthorized();
                }

                var replies = await dispatcher.QueryAsync(
                    new ListRepliesQuery(announcementId, userId, role.ToString()),
                    cancellationToken);

                return Results.Ok(replies);
            })
            .WithName("ListAnnouncementReplies")
            .Produces<IReadOnlyList<AnnouncementReplyDto>>();

        group.MapPost("/{announcementId:guid}/replies", async (
                Guid announcementId,
                ReplyToAnnouncementRequest request,
                ICurrentUser currentUser,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
            {
                if (currentUser.UserId is not { } userId || currentUser.Role is not { } role)
                {
                    return Results.Unauthorized();
                }

                var reply = await dispatcher.SendAsync(
                    new ReplyToAnnouncementCommand(announcementId, userId, role.ToString(), request.Body),
                    cancellationToken);

                return Results.Created($"/api/v1/announcements/{announcementId}/replies/{reply.Id}", reply);
            })
            .WithName("ReplyToAnnouncement")
            .Produces<AnnouncementReplyDto>(StatusCodes.Status201Created);

        group.MapDelete("/{announcementId:guid}", async (
                Guid announcementId,
                ICurrentUser currentUser,
                IDispatcher dispatcher,
                INotificationWriter notifications,
                CancellationToken cancellationToken) =>
            {
                if (currentUser.UserId is not { } userId)
                {
                    return Results.Unauthorized();
                }

                await dispatcher.SendAsync(
                    new DeleteAnnouncementCommand(announcementId, userId),
                    cancellationToken);

                await notifications.WithdrawAsync($"/announcements/{announcementId}", cancellationToken);

                return Results.NoContent();
            })
            .WithName("DeleteAnnouncement")
            .RequireAuthorization(AuthorizationPolicies.TeacherOrAdmin)
            .Produces(StatusCodes.Status204NoContent);

        group.MapDelete("/{announcementId:guid}/replies/{replyId:guid}", async (
                Guid announcementId,
                Guid replyId,
                ICurrentUser currentUser,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
            {
                if (currentUser.UserId is not { } userId)
                {
                    return Results.Unauthorized();
                }

                await dispatcher.SendAsync(
                    new DeleteReplyCommand(announcementId, replyId, userId),
                    cancellationToken);

                return Results.NoContent();
            })
            .WithName("DeleteAnnouncementReply")
            .Produces(StatusCodes.Status204NoContent);

        return endpoints;
    }
}

internal sealed record PublishAnnouncementRequest(
    AnnouncementAudience Audience,
    Guid? SchoolClassId,
    Guid? RecipientUserId,
    string Title,
    string Body);

internal sealed record EditAnnouncementRequest(string Title, string Body);

internal sealed record ReplyToAnnouncementRequest(string Body);

