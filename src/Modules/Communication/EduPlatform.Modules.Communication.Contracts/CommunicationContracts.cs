namespace EduPlatform.Modules.Communication.Contracts;

public sealed record AnnouncementDto(
    Guid Id,
    Guid AuthorUserId,
    string AuthorName,
    string Audience,
    Guid? SchoolClassId,
    string? SchoolClassName,
    string Title,
    string Body,
    DateTimeOffset PublishedAt,
    DateTimeOffset EditableUntil,
    DateTimeOffset? EditedAt,
    int RecipientCount);

public sealed record AnnouncementTargetDto(Guid SchoolClassId, string DisplayName);
