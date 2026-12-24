using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using EduPlatform.BuildingBlocks.Application.Messaging;
using EduPlatform.BuildingBlocks.Domain;
using EduPlatform.Modules.Content.Contracts;
using EduPlatform.Modules.Intelligence.Application.Abstractions;
using EduPlatform.Modules.Intelligence.Contracts;
using EduPlatform.Modules.Intelligence.Domain;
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

    private static readonly ConcurrentDictionary<Guid, SemaphoreSlim> Locks = new();

    public async Task<MaterialSummaryDto> HandleAsync(
        SummariseMaterialQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var material = await materials
            .FindStoredAsync(query.MaterialId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new DomainException("Material not found.");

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

        if (!allowed.Contains(material.TeachingAssignmentId))
        {
            throw new ForbiddenException("This material is not yours.");
        }

        var pages = chunks
            .Where(chunk => chunk.PageNumber is not null)
            .Select(chunk => chunk.PageNumber!.Value)
            .Distinct()
            .Count();

        var fingerprint = Fingerprint(chunks);

        var cached = await ReadCachedAsync(query.MaterialId, fingerprint, cancellationToken).ConfigureAwait(false);

        if (cached is not null)
        {
            return new MaterialSummaryDto(query.MaterialId, material.Title, cached, pages);
        }

        var gate = Locks.GetOrAdd(query.MaterialId, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            cached = await ReadCachedAsync(query.MaterialId, fingerprint, cancellationToken).ConfigureAwait(false);

            if (cached is not null)
            {
                return new MaterialSummaryDto(query.MaterialId, material.Title, cached, pages);
            }

            var text = await WriteSummaryAsync(
                query.MaterialId, material.Title, chunks, fingerprint, cancellationToken).ConfigureAwait(false);

            return new MaterialSummaryDto(query.MaterialId, material.Title, text, pages);
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<string?> ReadCachedAsync(
        Guid materialId,
        string fingerprint,
        CancellationToken cancellationToken)
    {
        var saved = await repository.FindSummaryAsync(materialId, cancellationToken).ConfigureAwait(false);

        return saved is not null && saved.Matches(fingerprint) ? saved.Text : null;
    }

    private async Task<string> WriteSummaryAsync(
        Guid materialId,
        string title,
        IReadOnlyList<MaterialChunk> chunks,
        string fingerprint,
        CancellationToken cancellationToken)
    {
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

        var result = await generator
            .SummariseAsync(title, sections, cancellationToken)
            .ConfigureAwait(false);

        if (!result.Succeeded)
        {
            throw new DomainException(FailureMessage(result.FailureReason));
        }

        var stale = await repository.FindSummaryAsync(materialId, cancellationToken).ConfigureAwait(false);

        if (stale is not null)
        {
            repository.RemoveSummary(stale);
            await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        repository.AddSummary(MaterialSummary.Create(materialId, result.Text, fingerprint));
        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return result.Text;
    }

    private static string FailureMessage(string? reason) => reason switch
    {
        "no-text" => "Материалът няма разчетен текст, който да се обобщи.",
        "refusal" => "Моделът отказа да обобщи този материал.",
        "max-tokens" => "Обобщението не се побра в отговора. Опитайте отново.",
        _ => "Обобщението не успя. Опитайте отново.",
    };

    private static string Fingerprint(IReadOnlyList<MaterialChunk> chunks)
    {
        using var hash = SHA256.Create();
        using var stream = new MemoryStream();

        foreach (var chunk in chunks.OrderBy(chunk => chunk.Index))
        {
            var bytes = Encoding.UTF8.GetBytes(chunk.Content);
            stream.Write(bytes, 0, bytes.Length);
        }

        stream.Position = 0;

        return Convert.ToHexStringLower(hash.ComputeHash(stream));
    }
}
