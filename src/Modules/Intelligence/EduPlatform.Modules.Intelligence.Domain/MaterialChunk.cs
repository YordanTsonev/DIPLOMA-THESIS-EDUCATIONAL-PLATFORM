using EduPlatform.BuildingBlocks.Domain;

namespace EduPlatform.Modules.Intelligence.Domain;

public sealed class MaterialChunk : AggregateRoot
{
    public const int Dimensions = 1024;
    public const int MaxContentLength = 4000;

    private MaterialChunk(
        Guid id,
        Guid materialId,
        Guid teachingAssignmentId,
        int index,
        string content,
        int? pageNumber)
        : base(id)
    {
        MaterialId = materialId;
        TeachingAssignmentId = teachingAssignmentId;
        Index = index;
        Content = content;
        PageNumber = pageNumber;
        CreatedAt = DateTimeOffset.UtcNow;
    }

    private MaterialChunk() { }

    public Guid MaterialId { get; private set; }

    public Guid TeachingAssignmentId { get; private set; }

    public int Index { get; private set; }

    public string Content { get; private set; } = string.Empty;

    public int? PageNumber { get; private set; }

    public float[]? Embedding { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public bool IsEmbedded => Embedding is not null;

    public static MaterialChunk Create(
        Guid materialId,
        Guid teachingAssignmentId,
        int index,
        string content,
        int? pageNumber = null)
    {
        if (materialId == Guid.Empty)
        {
            throw new DomainException("The material is required.");
        }

        if (index < 0)
        {
            throw new DomainException("The chunk index cannot be negative.");
        }

        var trimmed = content?.Trim();

        if (string.IsNullOrEmpty(trimmed))
        {
            throw new DomainException("A chunk cannot be empty.");
        }

        if (trimmed.Length > MaxContentLength)
        {
            throw new DomainException($"A chunk must not exceed {MaxContentLength} characters.");
        }

        return new MaterialChunk(
            Guid.CreateVersion7(), materialId, teachingAssignmentId, index, trimmed, pageNumber);
    }

    public void Embed(float[] embedding)
    {
        ArgumentNullException.ThrowIfNull(embedding);

        if (embedding.Length != Dimensions)
        {
            throw new DomainException($"An embedding must have exactly {Dimensions} dimensions.");
        }

        Embedding = embedding;
    }
}
