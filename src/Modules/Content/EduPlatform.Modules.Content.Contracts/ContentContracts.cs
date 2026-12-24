namespace EduPlatform.Modules.Content.Contracts;

public sealed record MaterialFolderDto(Guid Id, Guid TeachingAssignmentId, string Name);

public sealed record MaterialDto(
    Guid Id,
    Guid TeachingAssignmentId,
    Guid? FolderId,
    string Kind,
    string Title,
    string? Description,
    string? FileName,
    string? ContentType,
    long? SizeBytes,
    string? Url,
    DateTimeOffset CreatedAt);

public sealed record StoredMaterialDto(
    Guid Id,
    Guid TeachingAssignmentId,
    string Title,
    string FileName,
    string ContentType);

public interface IMaterialDirectory
{
    Task<IReadOnlyList<StoredMaterialDto>> ListStoredAsync(CancellationToken cancellationToken = default);

    Task<StoredMaterialDto?> FindStoredAsync(Guid materialId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> ListStoredIdsAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<StoredMaterialDto>> ListStoredForAssignmentsAsync(
        IReadOnlyCollection<Guid> teachingAssignmentIds,
        CancellationToken cancellationToken = default);

    Task<Stream?> OpenAsync(Guid materialId, CancellationToken cancellationToken = default);
}
