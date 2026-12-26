using EduPlatform.BuildingBlocks.Domain;

namespace EduPlatform.Modules.SchoolStructure.Domain;

public sealed class CalendarNote : AggregateRoot
{
    public const int MaxTextLength = 2000;

    private CalendarNote(Guid id, Guid ownerUserId, DateOnly date, string text)
        : base(id)
    {
        OwnerUserId = ownerUserId;
        Date = date;
        Text = text;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    private CalendarNote() { }

    public Guid OwnerUserId { get; private set; }

    public DateOnly Date { get; private set; }

    public string Text { get; private set; } = null!;

    public DateTimeOffset UpdatedAt { get; private set; }

    public static CalendarNote Create(Guid ownerUserId, DateOnly date, string? text)
    {
        if (ownerUserId == Guid.Empty)
        {
            throw new DomainException("The owner of the note is required.");
        }

        return new CalendarNote(Guid.CreateVersion7(), ownerUserId, date, Clean(text));
    }

    public void Rewrite(string? text)
    {
        Text = Clean(text);
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public bool BelongsTo(Guid userId) => OwnerUserId == userId;

    private static string Clean(string? text)
    {
        var trimmed = text?.Trim() ?? string.Empty;

        if (trimmed.Length == 0)
        {
            throw new DomainException("A note cannot be empty.");
        }

        if (trimmed.Length > MaxTextLength)
        {
            throw new DomainException($"A note must not exceed {MaxTextLength} characters.");
        }

        return trimmed;
    }
}
