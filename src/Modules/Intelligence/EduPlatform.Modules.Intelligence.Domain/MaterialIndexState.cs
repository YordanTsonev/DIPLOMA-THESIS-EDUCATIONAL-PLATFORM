using EduPlatform.BuildingBlocks.Domain;

namespace EduPlatform.Modules.Intelligence.Domain;

public enum MaterialIndexStatus
{
    Pending = 0,
    Indexed = 1,
    Unsupported = 2,
    Empty = 3,
    Failed = 4,
}

public sealed class MaterialIndexState : AggregateRoot
{
    public const int MaxAttempts = 3;
    public const int MaxErrorLength = 500;

    private MaterialIndexState(Guid id, Guid materialId)
        : base(id)
    {
        MaterialId = materialId;
        Status = MaterialIndexStatus.Pending;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    private MaterialIndexState() { }

    public Guid MaterialId { get; private set; }

    public MaterialIndexStatus Status { get; private set; }

    public int Attempts { get; private set; }

    public int ChunkCount { get; private set; }

    public string? Error { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public bool ShouldRetry => Status == MaterialIndexStatus.Failed && Attempts < MaxAttempts;

    public bool IsDone => Status is MaterialIndexStatus.Indexed
        or MaterialIndexStatus.Unsupported
        or MaterialIndexStatus.Empty;

    public static MaterialIndexState Create(Guid materialId)
    {
        if (materialId == Guid.Empty)
        {
            throw new DomainException("The material is required.");
        }

        return new MaterialIndexState(Guid.CreateVersion7(), materialId);
    }

    public void MarkIndexed(int chunkCount)
    {
        Status = MaterialIndexStatus.Indexed;
        ChunkCount = chunkCount;
        Error = null;
        Touch();
    }

    public void MarkUnsupported()
    {
        Status = MaterialIndexStatus.Unsupported;
        ChunkCount = 0;
        Error = null;
        Touch();
    }

    public void MarkEmpty()
    {
        Status = MaterialIndexStatus.Empty;
        ChunkCount = 0;
        Error = null;
        Touch();
    }

    public void MarkFailed(string? error)
    {
        Status = MaterialIndexStatus.Failed;
        Attempts++;
        Error = Shorten(error);
        Touch();
    }

    private void Touch() => UpdatedAt = DateTimeOffset.UtcNow;

    private static string? Shorten(string? error) => error is null || error.Length <= MaxErrorLength
        ? error
        : error[..MaxErrorLength];
}
