using EduPlatform.Modules.Communication.Contracts;
using EduPlatform.Modules.Communication.Domain;

namespace EduPlatform.Modules.Communication.Application.Abstractions;

public interface IAnnouncementRepository
{
    void Add(Announcement announcement);

    void Remove(Announcement announcement);

    Task DiscardPendingNotificationsAsync(string link, CancellationToken cancellationToken = default);

    Task<Announcement?> FindAsync(Guid announcementId, CancellationToken cancellationToken = default);

    void EnqueueNotification(Guid recipientUserId, string kind, string title, string? body, string? link);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}

public sealed record AnnouncementViewer(
    Guid UserId,
    string Role,
    IReadOnlyCollection<Guid> SchoolClassIds,
    IReadOnlyCollection<Guid> StudentUserIds);

public interface IAnnouncementReadStore
{
    Task<AnnouncementDto?> FindAsync(Guid announcementId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AnnouncementReplyDto>> ListRepliesAsync(
        Guid announcementId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AnnouncementDto>> ListAsync(
        AnnouncementViewer viewer,
        CancellationToken cancellationToken = default);
}
