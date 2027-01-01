using EduPlatform.BuildingBlocks.Domain;

namespace EduPlatform.Modules.Intelligence.Domain;

public sealed class MaterialSummary : AggregateRoot
{
    private MaterialSummary(Guid id, Guid materialId, string text, string fingerprint)
        : base(id)
    {
        MaterialId = materialId;
        Text = text;
        Fingerprint = fingerprint;
        CreatedAt = DateTimeOffset.UtcNow;
    }

    private MaterialSummary() { }

    public Guid MaterialId { get; private set; }

    public string Text { get; private set; } = string.Empty;

    public string Fingerprint { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public static MaterialSummary Create(Guid materialId, string text, string fingerprint)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new DomainException("A summary cannot be empty.");
        }

        if (string.IsNullOrWhiteSpace(fingerprint))
        {
            throw new DomainException("A summary needs the fingerprint of its material.");
        }

        return new MaterialSummary(Guid.CreateVersion7(), materialId, text, fingerprint);
    }

    public bool Matches(string fingerprint) =>
        string.Equals(Fingerprint, fingerprint, StringComparison.Ordinal);
}
