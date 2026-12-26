using EduPlatform.BuildingBlocks.Domain;

namespace EduPlatform.Modules.Communication.Domain;

public sealed class AnnouncementReply : Entity
{
    public const int MaxBodyLength = 2000;

    internal AnnouncementReply(
        Guid id,
        Guid announcementId,
        Guid studentUserId,
        Guid authorUserId,
        string authorName,
        string body)
        : base(id)
    {
        AnnouncementId = announcementId;
        StudentUserId = studentUserId;
        AuthorUserId = authorUserId;
        AuthorName = authorName;
        Body = body;
        PostedAt = DateTimeOffset.UtcNow;
    }

    private AnnouncementReply() { }

    public Guid AnnouncementId { get; private set; }

    public Guid StudentUserId { get; private set; }

    public Guid AuthorUserId { get; private set; }

    public string AuthorName { get; private set; } = string.Empty;

    public string Body { get; private set; } = string.Empty;

    public DateTimeOffset PostedAt { get; private set; }
}
