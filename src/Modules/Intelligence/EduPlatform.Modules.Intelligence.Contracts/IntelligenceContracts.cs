namespace EduPlatform.Modules.Intelligence.Contracts;

public sealed record MaterialIndexStateDto(
    Guid MaterialId,
    string Title,
    int ChunkCount,
    int EmbeddedCount,
    DateTimeOffset? IndexedAt);

public sealed record MaterialSummaryDto(
    Guid MaterialId,
    string Title,
    string Text,
    int PageCount);
