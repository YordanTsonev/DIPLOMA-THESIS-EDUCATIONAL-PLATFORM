using EduPlatform.BuildingBlocks.Application.Messaging;
using EduPlatform.BuildingBlocks.Domain;
using EduPlatform.Modules.Content.Contracts;
using EduPlatform.Modules.Intelligence.Application.Abstractions;
using EduPlatform.Modules.Intelligence.Contracts;
using EduPlatform.Modules.SchoolStructure.Contracts;

namespace EduPlatform.Modules.Intelligence.Application.UseCases;

public sealed record SummariseMaterialQuery(Guid MaterialId, Guid UserId, string Role)
    : IQuery<MaterialSummaryDto>;

internal sealed class SummariseMaterialHandler(
    IIntelligenceRepository repository,
    ISummaryGenerator generator,
    IMaterialDirectory materials,
    ISchoolDirectory school) : IQueryHandler<SummariseMaterialQuery, MaterialSummaryDto>
{
    private const int MaxCharacters = 200_000;

    public async Task<MaterialSummaryDto> HandleAsync(
        SummariseMaterialQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var chunks = await repository
            .ListChunksAsync(query.MaterialId, cancellationToken)
            .ConfigureAwait(false);

        if (chunks.Count == 0)
        {
            throw new DomainException("This material has not been indexed yet.");
        }

        var assignments = await school
            .ListAssignmentsForUserAsync(query.UserId, query.Role, cancellationToken)
            .ConfigureAwait(false);

        var allowed = assignments.Select(assignment => assignment.Id).ToHashSet();

        if (!allowed.Contains(chunks[0].TeachingAssignmentId))
        {
            throw new ForbiddenException("This material is not yours.");
        }

        var sections = new List<string>();
        var total = 0;

        foreach (var chunk in chunks.OrderBy(chunk => chunk.Index))
        {
            if (total + chunk.Content.Length > MaxCharacters)
            {
                break;
            }

            sections.Add(chunk.Content);
            total += chunk.Content.Length;
        }

        var stored = await materials.ListStoredAsync(cancellationToken).ConfigureAwait(false);
        var title = stored.FirstOrDefault(item => item.Id == query.MaterialId)?.Title ?? "Учебен материал";

        var text = await generator
            .SummariseAsync(title, sections, cancellationToken)
            .ConfigureAwait(false);

        var pages = chunks
            .Where(chunk => chunk.PageNumber is not null)
            .Select(chunk => chunk.PageNumber!.Value)
            .Distinct()
            .Count();

        return new MaterialSummaryDto(query.MaterialId, title, text, pages);
    }
}
