using EduPlatform.BuildingBlocks.Domain;

namespace EduPlatform.Modules.Intelligence.Domain;

public sealed class AiUsage : AggregateRoot
{
    private AiUsage(Guid id, Guid userId, DateOnly day)
        : base(id)
    {
        UserId = userId;
        Day = day;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    private AiUsage() { }

    public Guid UserId { get; private set; }

    public DateOnly Day { get; private set; }

    public int Calls { get; private set; }

    public long InputTokens { get; private set; }

    public long OutputTokens { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static AiUsage Create(Guid userId, DateOnly day)
    {
        if (userId == Guid.Empty)
        {
            throw new DomainException("The user is required.");
        }

        return new AiUsage(Guid.CreateVersion7(), userId, day);
    }

    public bool HasRoom(int dailyCallLimit) => Calls < dailyCallLimit;

    public void Record(int inputTokens, int outputTokens)
    {
        if (inputTokens < 0 || outputTokens < 0)
        {
            throw new DomainException("A token count cannot be negative.");
        }

        Calls++;
        InputTokens += inputTokens;
        OutputTokens += outputTokens;
        UpdatedAt = DateTimeOffset.UtcNow;
    }
}
