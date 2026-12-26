using EduPlatform.Modules.Communication.Contracts;
using EduPlatform.Modules.Communication.Domain;

namespace EduPlatform.Modules.Communication.Application.Abstractions;

public interface IAnnouncementRepository
{
    void Add(Announcement announcement);

    Task<Announcement?> FindAsync(Guid announcementId, CancellationToken cancellationToken = default);

    void EnqueueNotification(Guid recipientUserId, string kind, string title, string? body, string? link);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}

public interface IAnnouncementReadStore
{
    Task<AnnouncementDto?> FindAsync(Guid announcementId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AnnouncementReplyDto>> ListRepliesAsync(
        Guid announcementId,
        Guid? onlyFromUserId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AnnouncementDto>> ListAsync(
        IReadOnlyCollection<Guid> schoolClassIds,
        bool everything,
        CancellationToken cancellationToken = default);
}
