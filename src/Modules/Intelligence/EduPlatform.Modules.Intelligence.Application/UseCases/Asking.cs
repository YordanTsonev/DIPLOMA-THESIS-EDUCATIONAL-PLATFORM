using EduPlatform.BuildingBlocks.Application.Messaging;
using EduPlatform.BuildingBlocks.Domain;
using EduPlatform.Modules.Content.Contracts;
using EduPlatform.Modules.Intelligence.Application.Abstractions;
using EduPlatform.Modules.Intelligence.Contracts;
using EduPlatform.Modules.SchoolStructure.Contracts;

namespace EduPlatform.Modules.Intelligence.Application.UseCases;

public sealed record AskQuery(string Question, Guid UserId, string Role, Guid? TeachingAssignmentId)
    : IQuery<AnswerDto>;

internal sealed class AskHandler(
    IChunkSearch search,
    IEmbeddingClient embeddings,
    IAnswerGenerator generator,
    IMaterialDirectory materials,
    ISchoolDirectory school) : IQueryHandler<AskQuery, AnswerDto>
{
    private const int ContextSize = 5;

    public async Task<AnswerDto> HandleAsync(AskQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var question = query.Question?.Trim();

        if (string.IsNullOrEmpty(question))
        {
            throw new DomainException("A question is required.");
        }

        var assignments = await school
            .ListAssignmentsForUserAsync(query.UserId, query.Role, cancellationToken)
            .ConfigureAwait(false);

        var allowed = assignments.Select(assignment => assignment.Id).ToHashSet();

        if (query.TeachingAssignmentId is { } requested)
        {
            if (!allowed.Contains(requested))
            {
                throw new ForbiddenException("This subject is not yours.");
            }

            allowed = [requested];
        }

        if (allowed.Count == 0)
        {
            return new AnswerDto("Още нямате предмети с учебни материали.", []);
        }

        var vectors = await embeddings.EmbedAsync([question], cancellationToken).ConfigureAwait(false);

        var chunks = await search
            .SearchAsync(vectors[0], [.. allowed], ContextSize, cancellationToken)
            .ConfigureAwait(false);

        if (chunks.Count == 0)
        {
            return new AnswerDto("В материалите по твоите предмети няма нищо по този въпрос.", []);
        }

        var stored = await materials.ListStoredAsync(cancellationToken).ConfigureAwait(false);
        var titles = stored.ToDictionary(item => item.Id, item => item.Title);

        var context = chunks
            .Select(chunk => new AnswerContext(
                chunk.MaterialId,
                titles.GetValueOrDefault(chunk.MaterialId, "Учебен материал"),
                chunk.PageNumber,
                chunk.Content))
            .ToList();

        var text = await generator.AnswerAsync(question, context, cancellationToken).ConfigureAwait(false);

        var sources = context
            .Select(item => new AnswerSourceDto(
                item.MaterialId,
                item.MaterialTitle,
                item.PageNumber,
                Excerpt(item.Content)))
            .ToList();

        return new AnswerDto(text, sources);
    }

    private static string Excerpt(string content) =>
        content.Length <= 220 ? content : content[..220].TrimEnd() + "…";
}
