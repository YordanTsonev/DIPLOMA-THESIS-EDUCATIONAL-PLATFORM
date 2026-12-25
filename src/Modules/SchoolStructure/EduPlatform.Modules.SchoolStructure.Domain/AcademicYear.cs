using EduPlatform.BuildingBlocks.Domain;

namespace EduPlatform.Modules.SchoolStructure.Domain;

public sealed class AcademicYear : AggregateRoot
{
    public const int MaxNameLength = 20;

    private AcademicYear(Guid id, string name, DateOnly startsOn, DateOnly endsOn)
        : base(id)
    {
        Name = name;
        StartsOn = startsOn;
        EndsOn = endsOn;
    }

    private AcademicYear() { }

    public string Name { get; private set; } = null!;

    public DateOnly StartsOn { get; private set; }

    public DateOnly EndsOn { get; private set; }

    public bool IsCurrent { get; private set; }

    public DateOnly? FirstTermEndsOn { get; private set; }

    public DateOnly? SecondTermStartsOn { get; private set; }

    public bool HasTerms => FirstTermEndsOn is not null && SecondTermStartsOn is not null;

    public static AcademicYear Create(string? name, DateOnly startsOn, DateOnly endsOn)
    {
        var trimmed = name?.Trim() ?? string.Empty;

        if (trimmed.Length == 0)
        {
            throw new DomainException("Academic year name is required.");
        }

        if (trimmed.Length > MaxNameLength)
        {
            throw new DomainException($"Academic year name must not exceed {MaxNameLength} characters.");
        }

        if (endsOn <= startsOn)
        {
            throw new DomainException("An academic year must end after it starts.");
        }

        return new AcademicYear(Guid.CreateVersion7(), trimmed, startsOn, endsOn);
    }

    public bool Covers(DateOnly date) => date >= StartsOn && date <= EndsOn;

    public void MarkCurrent() => IsCurrent = true;

    public void ClearCurrent() => IsCurrent = false;

    public void SetTerms(DateOnly firstTermEndsOn, DateOnly secondTermStartsOn)
    {
        if (firstTermEndsOn <= StartsOn)
        {
            throw new DomainException("The first term must end after the academic year starts.");
        }

        if (secondTermStartsOn <= firstTermEndsOn)
        {
            throw new DomainException("The second term must start after the first term ends.");
        }

        if (secondTermStartsOn >= EndsOn)
        {
            throw new DomainException("The second term must start before the academic year ends.");
        }

        FirstTermEndsOn = firstTermEndsOn;
        SecondTermStartsOn = secondTermStartsOn;
    }

    public void ClearTerms()
    {
        FirstTermEndsOn = null;
        SecondTermStartsOn = null;
    }

    public int? TermFor(DateOnly date)
    {
        if (FirstTermEndsOn is not { } firstEnds || SecondTermStartsOn is not { } secondStarts)
        {
            return null;
        }

        if (!Covers(date))
        {
            return null;
        }

        if (date <= firstEnds)
        {
            return 1;
        }

        return date >= secondStarts ? 2 : null;
    }
}
