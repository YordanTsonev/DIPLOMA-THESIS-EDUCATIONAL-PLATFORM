using EduPlatform.BuildingBlocks.Domain;

namespace EduPlatform.Modules.Intelligence.Domain;

public sealed class MaterialSummary : AggregateRoot
{
    private MaterialSummary(Guid id, Guid materialId, string text, int chunkCount)
        : base(id)
    {
        MaterialId = materialId;
        Text = text;
        ChunkCount = chunkCount;
        CreatedAt = DateTimeOffset.UtcNow;
    }

    private MaterialSummary() { }

    public Guid MaterialId { get; private set; }

    public string Text { get; private set; } = string.Empty;

    public int ChunkCount { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static MaterialSummary Create(Guid materialId, string text, int chunkCount)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new DomainException("A summary cannot be empty.");
        }

        return new MaterialSummary(Guid.CreateVersion7(), materialId, text, chunkCount);
    }

    public bool Matches(int chunkCount) => ChunkCount == chunkCount;
}
