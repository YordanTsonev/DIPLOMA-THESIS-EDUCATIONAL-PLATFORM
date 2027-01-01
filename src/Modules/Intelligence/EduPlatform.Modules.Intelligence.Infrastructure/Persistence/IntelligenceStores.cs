using EduPlatform.Modules.Intelligence.Application.Abstractions;
using EduPlatform.Modules.Intelligence.Domain;
using Microsoft.EntityFrameworkCore;
using Pgvector;

namespace EduPlatform.Modules.Intelligence.Infrastructure.Persistence;

internal sealed class IntelligenceRepository(IntelligenceDbContext dbContext) : IIntelligenceRepository
{
    public async Task<IReadOnlyList<MaterialChunk>> ListChunksAsync(
        Guid materialId,
        CancellationToken cancellationToken = default) =>
        await dbContext.MaterialChunks
            .Where(chunk => chunk.MaterialId == materialId)
            .OrderBy(chunk => chunk.Index)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<MaterialChunk>> ListPendingEmbeddingAsync(
        int limit,
        CancellationToken cancellationToken = default) =>
        await dbContext.MaterialChunks
            .Where(chunk => chunk.Embedding == null)
            .OrderBy(chunk => chunk.CreatedAt)
            .Take(limit)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<Guid>> ListIndexedMaterialIdsAsync(
        CancellationToken cancellationToken = default) =>
        await dbContext.MaterialChunks
            .AsNoTracking()
            .Select(chunk => chunk.MaterialId)
            .Distinct()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<Guid>> ListKnownMaterialIdsAsync(
        CancellationToken cancellationToken = default)
    {
        var chunked = await dbContext.MaterialChunks
            .AsNoTracking()
            .Select(chunk => chunk.MaterialId)
            .Distinct()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var summarised = await dbContext.MaterialSummaries
            .AsNoTracking()
            .Select(summary => summary.MaterialId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var tracked = await dbContext.MaterialIndexStates
            .AsNoTracking()
            .Select(state => state.MaterialId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return [.. chunked.Union(summarised).Union(tracked)];
    }

    public async Task<IReadOnlyList<MaterialIndexState>> ListStatesAsync(
        CancellationToken cancellationToken = default) =>
        await dbContext.MaterialIndexStates
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public Task<MaterialIndexState?> FindStateAsync(
        Guid materialId,
        CancellationToken cancellationToken = default) =>
        dbContext.MaterialIndexStates
            .FirstOrDefaultAsync(state => state.MaterialId == materialId, cancellationToken);

    public void AddState(MaterialIndexState state) => dbContext.MaterialIndexStates.Add(state);

    public Task<AiUsage?> FindUsageAsync(
        Guid userId,
        DateOnly day,
        CancellationToken cancellationToken = default) =>
        dbContext.AiUsage
            .FirstOrDefaultAsync(usage => usage.UserId == userId && usage.Day == day, cancellationToken);

    public void AddUsage(AiUsage usage) => dbContext.AiUsage.Add(usage);

    public async Task RemoveAllForMaterialAsync(
        Guid materialId,
        CancellationToken cancellationToken = default)
    {
        await dbContext.MaterialChunks
            .Where(chunk => chunk.MaterialId == materialId)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);

        await dbContext.MaterialSummaries
            .Where(summary => summary.MaterialId == materialId)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);

        await dbContext.MaterialIndexStates
            .Where(state => state.MaterialId == materialId)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public Task<MaterialSummary?> FindSummaryAsync(
        Guid materialId,
        CancellationToken cancellationToken = default) =>
        dbContext.MaterialSummaries
            .FirstOrDefaultAsync(summary => summary.MaterialId == materialId, cancellationToken);

    public void AddSummary(MaterialSummary summary) =>
        dbContext.MaterialSummaries.Add(summary);

    public void RemoveSummary(MaterialSummary summary) =>
        dbContext.MaterialSummaries.Remove(summary);

    public void AddRange(IReadOnlyCollection<MaterialChunk> chunks) =>
        dbContext.MaterialChunks.AddRange(chunks);

    public void RemoveForMaterial(Guid materialId) =>
        dbContext.MaterialChunks.RemoveRange(
            dbContext.MaterialChunks.Where(chunk => chunk.MaterialId == materialId));

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        dbContext.SaveChangesAsync(cancellationToken);
}

internal sealed class ChunkSearch(IntelligenceDbContext dbContext) : IChunkSearch
{
    public async Task<IReadOnlyList<MaterialChunk>> SearchAsync(
        float[] query,
        IReadOnlyCollection<Guid> teachingAssignmentIds,
        int limit,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(teachingAssignmentIds);

        if (teachingAssignmentIds.Count == 0)
        {
            return [];
        }

        var target = new Vector(query);
        var owners = teachingAssignmentIds.ToArray();

        const string sql =
            "SELECT * FROM intelligence.material_chunks "
            + "WHERE embedding IS NOT NULL AND teaching_assignment_id = ANY({0}) "
            + "ORDER BY embedding <=> {1} LIMIT {2}";

        return await dbContext.MaterialChunks
            .FromSqlRaw(sql, owners, target, limit)
            .AsNoTracking()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }
}
