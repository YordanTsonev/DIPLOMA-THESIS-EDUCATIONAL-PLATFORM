using EduPlatform.Api.Authorization;
using EduPlatform.BuildingBlocks.Application.Messaging;
using EduPlatform.Modules.Communication.Application.UseCases;
using EduPlatform.Modules.Communication.Contracts;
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
            .RequireAuthorization(AuthorizationPolicies.TeacherOrAdmin)
            .WithName("ListAnnouncementTargets")
            .Produces<IReadOnlyList<AnnouncementTargetDto>>();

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
                        request.SchoolClassId,
                        request.Title,
                        request.Body),
                    cancellationToken);

                return Results.Created($"/api/v1/announcements/{announcement.Id}", announcement);
            })
            .RequireAuthorization(AuthorizationPolicies.TeacherOrAdmin)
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

        group.MapPost("/{announcementId:guid}/answers", async (
                Guid announcementId,
                AnswerReplyRequest request,
                ICurrentUser currentUser,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
            {
                if (currentUser.UserId is not { } userId)
                {
                    return Results.Unauthorized();
                }

                var answer = await dispatcher.SendAsync(
                    new AnswerReplyCommand(announcementId, userId, request.StudentUserId, request.Body),
                    cancellationToken);

                return Results.Created($"/api/v1/announcements/{announcementId}/replies/{answer.Id}", answer);
            })
            .WithName("AnswerAnnouncementReply")
            .RequireAuthorization(AuthorizationPolicies.TeacherOrAdmin)
            .Produces<AnnouncementReplyDto>(StatusCodes.Status201Created);

        return endpoints;
    }
}

internal sealed record PublishAnnouncementRequest(Guid? SchoolClassId, string Title, string Body);

internal sealed record EditAnnouncementRequest(string Title, string Body);

internal sealed record ReplyToAnnouncementRequest(string Body);

internal sealed record AnswerReplyRequest(Guid StudentUserId, string Body);
