using EduPlatform.BuildingBlocks.Application.Messaging;
using EduPlatform.BuildingBlocks.Domain;
using EduPlatform.Modules.Content.Contracts;
using EduPlatform.Modules.Intelligence.Application.Abstractions;
using EduPlatform.Modules.Intelligence.Domain;
using Microsoft.Extensions.Logging;

namespace EduPlatform.Modules.Intelligence.Application.UseCases;

public sealed record IndexMaterialCommand(Guid MaterialId) : ICommand<int>;

internal sealed class IndexMaterialHandler(
    IIntelligenceRepository repository,
    IMaterialDirectory materials,
    IEnumerable<ITextExtractor> extractors) : ICommandHandler<IndexMaterialCommand, int>
{
    public async Task<int> HandleAsync(IndexMaterialCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var material = await materials
            .FindStoredAsync(command.MaterialId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new DomainException("Material not found or it has no file.");

        var extractor = extractors.FirstOrDefault(
            candidate => candidate.Supports(material.FileName, material.ContentType));

        if (extractor is null)
        {
            return 0;
        }

        await using var content = await materials.OpenAsync(material.Id, cancellationToken)
            .ConfigureAwait(false);

        if (content is null)
        {
            return 0;
        }

        var pages = await extractor
            .ExtractAsync(content, material.FileName, cancellationToken)
            .ConfigureAwait(false);

        var pieces = Chunker.Split(pages);

        repository.RemoveForMaterial(material.Id);
        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        if (pieces.Count == 0)
        {
            return 0;
        }

        var chunks = pieces
            .Select(piece => MaterialChunk.Create(
                material.Id, material.TeachingAssignmentId, piece.Index, piece.Content, piece.PageNumber))
            .ToList();

        repository.AddRange(chunks);
        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return chunks.Count;
    }
}

public sealed record IndexNewMaterialsCommand : ICommand<int>;

internal sealed partial class IndexNewMaterialsHandler(
    IIntelligenceRepository repository,
    IMaterialDirectory materials,
    IDispatcher dispatcher,
    ILogger<IndexNewMaterialsHandler> logger) : ICommandHandler<IndexNewMaterialsCommand, int>
{
    public async Task<int> HandleAsync(IndexNewMaterialsCommand command, CancellationToken cancellationToken)
    {
        var stored = await materials.ListStoredAsync(cancellationToken).ConfigureAwait(false);

        if (stored.Count == 0)
        {
            return 0;
        }

        var indexed = await repository.ListIndexedMaterialIdsAsync(cancellationToken).ConfigureAwait(false);
        var known = indexed.ToHashSet();
        var added = 0;

        foreach (var material in stored.Where(item => !known.Contains(item.Id)))
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                added += await dispatcher
                    .SendAsync(new IndexMaterialCommand(material.Id), cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                IndexingFailed(logger, material.Id, exception);
            }
        }

        return added;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Indexing material {MaterialId} failed")]
    private static partial void IndexingFailed(ILogger logger, Guid materialId, Exception exception);
}

public sealed record PruneDeletedMaterialsCommand : ICommand<int>;

internal sealed class PruneDeletedMaterialsHandler(
    IIntelligenceRepository repository,
    IMaterialDirectory materials) : ICommandHandler<PruneDeletedMaterialsCommand, int>
{
    public async Task<int> HandleAsync(PruneDeletedMaterialsCommand command, CancellationToken cancellationToken)
    {
        var known = await repository.ListKnownMaterialIdsAsync(cancellationToken).ConfigureAwait(false);

        if (known.Count == 0)
        {
            return 0;
        }

        var stored = await materials.ListStoredIdsAsync(cancellationToken).ConfigureAwait(false);
        var alive = stored.ToHashSet();
        var removed = 0;

        foreach (var materialId in known.Where(id => !alive.Contains(id)))
        {
            await repository.RemoveAllForMaterialAsync(materialId, cancellationToken).ConfigureAwait(false);
            removed++;
        }

        return removed;
    }
}

public sealed record EmbedPendingChunksCommand(int Limit) : ICommand<int>;

internal sealed class EmbedPendingChunksHandler(
    IIntelligenceRepository repository,
    IEmbeddingClient embeddings) : ICommandHandler<EmbedPendingChunksCommand, int>
{
    public async Task<int> HandleAsync(EmbedPendingChunksCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var pending = await repository
            .ListPendingEmbeddingAsync(command.Limit, cancellationToken)
            .ConfigureAwait(false);

        if (pending.Count == 0)
        {
            return 0;
        }

        var vectors = await embeddings
            .EmbedAsync([.. pending.Select(chunk => chunk.Content)], cancellationToken)
            .ConfigureAwait(false);

        for (var index = 0; index < pending.Count; index++)
        {
            pending[index].Embed(vectors[index]);
        }

        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return pending.Count;
    }
}
