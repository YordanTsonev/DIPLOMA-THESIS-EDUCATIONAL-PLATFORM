namespace EduPlatform.Modules.Intelligence.Contracts;

public sealed record MaterialIndexStateDto(
    Guid MaterialId,
    string Title,
    int ChunkCount,
    int EmbeddedCount,
    DateTimeOffset? IndexedAt);

public sealed record AnswerSourceDto(
    Guid MaterialId,
    string MaterialTitle,
    int? PageNumber,
    string Excerpt);

public sealed record AnswerDto(string Text, IReadOnlyList<AnswerSourceDto> Sources);

public sealed record MaterialSummaryDto(
    Guid MaterialId,
    string Title,
    string Text,
    int PageCount);
