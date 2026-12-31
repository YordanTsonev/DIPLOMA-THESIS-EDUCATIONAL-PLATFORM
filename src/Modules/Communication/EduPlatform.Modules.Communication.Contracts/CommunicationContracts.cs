namespace EduPlatform.Modules.Communication.Contracts;

public sealed record AnnouncementDto(
    Guid Id,
    Guid AuthorUserId,
    string AuthorName,
    string Audience,
    Guid? SchoolClassId,
    string? SchoolClassName,
    Guid? RecipientUserId,
    string? RecipientName,
    string Title,
    string Body,
    DateTimeOffset PublishedAt,
    DateTimeOffset EditableUntil,
    DateTimeOffset? EditedAt,
    int RecipientCount);

public sealed record AnnouncementTargetDto(Guid SchoolClassId, string DisplayName);

public sealed record AnnouncementPersonDto(Guid UserId, string FullName);

public sealed record AnnouncementTargetsDto(
    IReadOnlyList<string> Audiences,
    IReadOnlyList<AnnouncementTargetDto> Classes,
    IReadOnlyList<AnnouncementPersonDto> Teachers);

public sealed record AnnouncementReplyDto(
    Guid Id,
    Guid AnnouncementId,
    Guid AuthorUserId,
    string AuthorName,
    string Body,
    DateTimeOffset PostedAt);
