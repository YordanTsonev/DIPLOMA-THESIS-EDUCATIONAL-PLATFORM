using EduPlatform.BuildingBlocks.Domain;

namespace EduPlatform.Modules.Communication.Domain;

public enum AnnouncementAudience
{
    SchoolClass = 1,
    School = 2,
}

public sealed class Announcement : AggregateRoot
{
    public const int MaxTitleLength = 160;
    public const int MaxBodyLength = 4000;
    public const int MaxNameLength = 200;
    public const int EditWindowMinutes = 15;

    private Announcement(
        Guid id,
        Guid authorUserId,
        string authorName,
        AnnouncementAudience audience,
        Guid? schoolClassId,
        string? schoolClassName,
        string title,
        string body)
        : base(id)
    {
        AuthorUserId = authorUserId;
        AuthorName = authorName;
        Audience = audience;
        SchoolClassId = schoolClassId;
        SchoolClassName = schoolClassName;
        Title = title;
        Body = body;
        PublishedAt = DateTimeOffset.UtcNow;
    }

    private Announcement() { }

    private readonly List<AnnouncementReply> _replies = [];

    public IReadOnlyCollection<AnnouncementReply> Replies => _replies.AsReadOnly();

    public Guid AuthorUserId { get; private set; }

    public string AuthorName { get; private set; } = string.Empty;

    public AnnouncementAudience Audience { get; private set; }

    public Guid? SchoolClassId { get; private set; }

    public string? SchoolClassName { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string Body { get; private set; } = string.Empty;

    public DateTimeOffset PublishedAt { get; private set; }

    public int RecipientCount { get; private set; }

    public DateTimeOffset? EditedAt { get; private set; }

    public void Edit(Guid editorUserId, string title, string body, DateTimeOffset now)
    {
        if (editorUserId != AuthorUserId)
        {
            throw new ForbiddenException("Only the author may edit an announcement.");
        }

        if (now > PublishedAt.AddMinutes(EditWindowMinutes))
        {
            throw new DomainException(
                $"An announcement may only be edited within {EditWindowMinutes} minutes of publishing.");
        }

        Title = Require(title, MaxTitleLength, "A title");
        Body = Require(body, MaxBodyLength, "A message");
        EditedAt = now;
    }

    public void RecordDelivery(int recipientCount)
    {
        if (recipientCount < 0)
        {
            throw new DomainException("The recipient count cannot be negative.");
        }

        RecipientCount = recipientCount;
    }

    public static Announcement ForClass(
        Guid authorUserId,
        string authorName,
        Guid schoolClassId,
        string schoolClassName,
        string title,
        string body)
    {
        if (schoolClassId == Guid.Empty)
        {
            throw new DomainException("A class is required.");
        }

        return new Announcement(
            Guid.CreateVersion7(),
            RequireAuthor(authorUserId),
            Require(authorName, MaxNameLength, "An author name"),
            AnnouncementAudience.SchoolClass,
            schoolClassId,
            Require(schoolClassName, MaxNameLength, "A class name"),
            Require(title, MaxTitleLength, "A title"),
            Require(body, MaxBodyLength, "A message"));
    }

    public static Announcement ForSchool(Guid authorUserId, string authorName, string title, string body) =>
        new(
            Guid.CreateVersion7(),
            RequireAuthor(authorUserId),
            Require(authorName, MaxNameLength, "An author name"),
            AnnouncementAudience.School,
            null,
            null,
            Require(title, MaxTitleLength, "A title"),
            Require(body, MaxBodyLength, "A message"));

    public AnnouncementReply Reply(Guid studentUserId, string studentName, string body)
    {
        var student = RequireAuthor(studentUserId);

        return Write(student, student, studentName, body);
    }

    public AnnouncementReply Answer(Guid authorUserId, string authorName, Guid studentUserId, string body)
    {
        if (authorUserId != AuthorUserId)
        {
            throw new ForbiddenException("Only the author may answer a reply.");
        }

        var student = RequireAuthor(studentUserId);

        if (!_replies.Any(reply => reply.StudentUserId == student))
        {
            throw new DomainException("That student has not written to this announcement.");
        }

        return Write(student, authorUserId, authorName, body);
    }

    private AnnouncementReply Write(Guid studentUserId, Guid authorUserId, string authorName, string body)
    {
        var reply = new AnnouncementReply(
            Guid.CreateVersion7(),
            Id,
            studentUserId,
            authorUserId,
            Require(authorName, MaxNameLength, "An author name"),
            Require(body, AnnouncementReply.MaxBodyLength, "A reply"));

        _replies.Add(reply);

        return reply;
    }

    private static Guid RequireAuthor(Guid authorUserId) =>
        authorUserId == Guid.Empty ? throw new DomainException("An author is required.") : authorUserId;

    private static string Require(string value, int maxLength, string what)
    {
        var trimmed = value?.Trim();

        if (string.IsNullOrEmpty(trimmed))
        {
            throw new DomainException($"{what} is required.");
        }

        return trimmed.Length > maxLength
            ? throw new DomainException($"{what} must not exceed {maxLength} characters.")
            : trimmed;
    }
}
