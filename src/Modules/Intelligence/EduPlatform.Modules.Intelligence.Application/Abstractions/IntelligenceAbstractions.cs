using EduPlatform.Modules.Intelligence.Domain;

namespace EduPlatform.Modules.Intelligence.Application.Abstractions;

public sealed record ExtractedPage(int Number, string Text);

public interface ITextExtractor
{
    bool Supports(string fileName, string contentType);

    Task<IReadOnlyList<ExtractedPage>> ExtractAsync(
        Stream content,
        string fileName,
        CancellationToken cancellationToken = default);
}

public interface IEmbeddingClient
{
    Task<IReadOnlyList<float[]>> EmbedAsync(
        IReadOnlyList<string> inputs,
        CancellationToken cancellationToken = default);
}

public interface IIntelligenceRepository
{
    Task<IReadOnlyList<MaterialChunk>> ListChunksAsync(
        Guid materialId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<MaterialChunk>> ListPendingEmbeddingAsync(
        int limit,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> ListIndexedMaterialIdsAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> ListKnownMaterialIdsAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<MaterialIndexState>> ListStatesAsync(CancellationToken cancellationToken = default);

    Task<MaterialIndexState?> FindStateAsync(Guid materialId, CancellationToken cancellationToken = default);

    void AddState(MaterialIndexState state);

    Task<MaterialSummary?> FindSummaryAsync(
        Guid materialId,
        CancellationToken cancellationToken = default);

    void AddSummary(MaterialSummary summary);

    void RemoveSummary(MaterialSummary summary);

    void AddRange(IReadOnlyCollection<MaterialChunk> chunks);

    void RemoveForMaterial(Guid materialId);

    Task RemoveAllForMaterialAsync(Guid materialId, CancellationToken cancellationToken = default);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}

public sealed record SummaryResult(bool Succeeded, string Text, string? FailureReason)
{
    public static SummaryResult Success(string text) => new(true, text, null);

    public static SummaryResult Failure(string reason) => new(false, string.Empty, reason);
}

public interface ISummaryGenerator
{
    Task<SummaryResult> SummariseAsync(
        string title,
        IReadOnlyList<string> sections,
        CancellationToken cancellationToken = default);

    Task<SummaryResult> CombineAsync(
        string title,
        IReadOnlyList<string> parts,
        CancellationToken cancellationToken = default);
}

public interface IChunkSearch
{
    Task<IReadOnlyList<MaterialChunk>> SearchAsync(
        float[] query,
        IReadOnlyCollection<Guid> teachingAssignmentIds,
        int limit,
        CancellationToken cancellationToken = default);
}
