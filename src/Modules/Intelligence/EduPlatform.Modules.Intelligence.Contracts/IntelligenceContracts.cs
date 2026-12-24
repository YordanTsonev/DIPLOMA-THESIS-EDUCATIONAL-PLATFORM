namespace EduPlatform.Modules.Intelligence.Contracts;

public sealed record MaterialIndexStateDto(Guid MaterialId, string Status);

public sealed record MaterialSummaryDto(
    Guid MaterialId,
    string Title,
    string Text,
    int PageCount);
