using EduPlatform.BuildingBlocks.Application.Messaging;
using EduPlatform.Modules.Content.Contracts;
using EduPlatform.Modules.Intelligence.Application.Abstractions;
using EduPlatform.Modules.Intelligence.Contracts;
using EduPlatform.Modules.Intelligence.Domain;
using EduPlatform.Modules.SchoolStructure.Contracts;

namespace EduPlatform.Modules.Intelligence.Application.UseCases;

public sealed record GetMaterialIndexStatesQuery(Guid UserId, string Role)
    : IQuery<IReadOnlyList<MaterialIndexStateDto>>;

internal sealed class GetMaterialIndexStatesHandler(
    IIntelligenceRepository repository,
    IMaterialDirectory materials,
    ISchoolDirectory school,
    IEnumerable<ITextExtractor> extractors)
    : IQueryHandler<GetMaterialIndexStatesQuery, IReadOnlyList<MaterialIndexStateDto>>
{
    public async Task<IReadOnlyList<MaterialIndexStateDto>> HandleAsync(
        GetMaterialIndexStatesQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var assignments = await school
            .ListAssignmentsForUserAsync(query.UserId, query.Role, cancellationToken)
            .ConfigureAwait(false);

        if (assignments.Count == 0)
        {
            return [];
        }

        var mine = await materials
            .ListStoredForAssignmentsAsync(
                [.. assignments.Select(assignment => assignment.Id)], cancellationToken)
            .ConfigureAwait(false);

        if (mine.Count == 0)
        {
            return [];
        }

        var states = await repository.ListStatesAsync(cancellationToken).ConfigureAwait(false);
        var tracked = states.ToDictionary(state => state.MaterialId);

        var indexed = await repository.ListIndexedMaterialIdsAsync(cancellationToken).ConfigureAwait(false);
        var hasChunks = indexed.ToHashSet();
        var readers = extractors.ToList();

        return
        [
            .. mine.Select(material => new MaterialIndexStateDto(
                material.Id,
                Describe(material, tracked, hasChunks, readers))),
        ];
    }

    private static string Describe(
        StoredMaterialDto material,
        IReadOnlyDictionary<Guid, MaterialIndexState> tracked,
        HashSet<Guid> hasChunks,
        IReadOnlyList<ITextExtractor> extractors)
    {
        if (tracked.TryGetValue(material.Id, out var state))
        {
            return state.Status switch
            {
                MaterialIndexStatus.Indexed => "indexed",
                MaterialIndexStatus.Unsupported => "unsupported",
                MaterialIndexStatus.Empty => "empty",
                MaterialIndexStatus.Failed => state.ShouldRetry ? "pending" : "failed",
                _ => "pending",
            };
        }

        if (hasChunks.Contains(material.Id))
        {
            return "indexed";
        }

        var supported = extractors.Any(
            extractor => extractor.Supports(material.FileName, material.ContentType));

        return supported ? "pending" : "unsupported";
    }
}
