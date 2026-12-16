using EduPlatform.BuildingBlocks.Application.Messaging;
using EduPlatform.Modules.Identity.Application.Abstractions;
using EduPlatform.Modules.Intelligence.Application.UseCases;
using EduPlatform.Modules.Intelligence.Contracts;

namespace EduPlatform.Api.Endpoints;

internal static class IntelligenceEndpoints
{
    public static IEndpointRouteBuilder MapIntelligenceEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/assistant")
            .WithTags("Assistant")
            .RequireAuthorization();

        group.MapPost("/ask", async (
                AskRequest request,
                ICurrentUser currentUser,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
            {
                if (currentUser.UserId is not { } userId)
                {
                    return Results.Unauthorized();
                }

                return Results.Ok(await dispatcher.QueryAsync(
                    new AskQuery(
                        request.Question,
                        userId,
                        currentUser.Role?.ToString() ?? string.Empty,
                        request.TeachingAssignmentId),
                    cancellationToken));
            })
            .WithName("AskAssistant")
            .Produces<AnswerDto>();

        group.MapPost("/materials/{materialId:guid}/summary", async (
                Guid materialId,
                ICurrentUser currentUser,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
            {
                if (currentUser.UserId is not { } userId)
                {
                    return Results.Unauthorized();
                }

                return Results.Ok(await dispatcher.QueryAsync(
                    new SummariseMaterialQuery(
                        materialId,
                        userId,
                        currentUser.Role?.ToString() ?? string.Empty),
                    cancellationToken));
            })
            .WithName("SummariseMaterial")
            .Produces<MaterialSummaryDto>();

        return endpoints;
    }
}

internal sealed record AskRequest(string Question, Guid? TeachingAssignmentId);
