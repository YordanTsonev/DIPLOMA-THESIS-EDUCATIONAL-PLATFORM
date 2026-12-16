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

    void AddRange(IReadOnlyCollection<MaterialChunk> chunks);

    void RemoveForMaterial(Guid materialId);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}

public sealed record AnswerContext(
    Guid MaterialId,
    string MaterialTitle,
    int? PageNumber,
    string Content);

public interface IAnswerGenerator
{
    Task<string> AnswerAsync(
        string question,
        IReadOnlyList<AnswerContext> context,
        CancellationToken cancellationToken = default);
}

public interface ISummaryGenerator
{
    Task<string> SummariseAsync(
        string title,
        IReadOnlyList<string> sections,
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
