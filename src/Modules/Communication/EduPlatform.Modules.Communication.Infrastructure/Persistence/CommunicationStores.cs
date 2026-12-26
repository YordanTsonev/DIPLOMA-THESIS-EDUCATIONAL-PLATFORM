using EduPlatform.BuildingBlocks.Infrastructure.Persistence;
using EduPlatform.Modules.Communication.Application.Abstractions;
using EduPlatform.Modules.Communication.Contracts;
using EduPlatform.Modules.Communication.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduPlatform.Modules.Communication.Infrastructure.Persistence;

internal sealed class AnnouncementRepository(CommunicationDbContext dbContext) : IAnnouncementRepository
{
    public void Add(Announcement announcement) => dbContext.Announcements.Add(announcement);

    public void Remove(Announcement announcement) => dbContext.Announcements.Remove(announcement);

    public Task DiscardPendingNotificationsAsync(string link, CancellationToken cancellationToken = default) =>
        OutboxDrain.DiscardNotificationsAsync(dbContext, link, cancellationToken);

    public async Task<Announcement?> FindAsync(
        Guid announcementId,
        CancellationToken cancellationToken = default) =>
        await dbContext.Announcements
            .Include(announcement => announcement.Replies)
            .FirstOrDefaultAsync(announcement => announcement.Id == announcementId, cancellationToken)
            .ConfigureAwait(false);

    public void EnqueueNotification(
        Guid recipientUserId,
        string kind,
        string title,
        string? body,
        string? link) =>
        dbContext.EnqueueNotification(
            new NotificationOutboxPayload(recipientUserId, kind, title, body, link));

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        dbContext.SaveChangesAsync(cancellationToken);
}

internal sealed class AnnouncementReadStore(CommunicationDbContext dbContext) : IAnnouncementReadStore
{
    public Task<AnnouncementDto?> FindAsync(
        Guid announcementId,
        CancellationToken cancellationToken = default) =>
        Project(dbContext.Announcements.AsNoTracking().Where(item => item.Id == announcementId))
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<AnnouncementDto>> ListAsync(
        IReadOnlyCollection<Guid> schoolClassIds,
        bool everything,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(schoolClassIds);

        var query = dbContext.Announcements.AsNoTracking();

        if (!everything)
        {
            var classes = schoolClassIds.ToList();

            query = query.Where(announcement =>
                announcement.SchoolClassId == null
                || classes.Contains(announcement.SchoolClassId.Value));
        }

        return await Project(query.OrderByDescending(announcement => announcement.PublishedAt))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<AnnouncementReplyDto>> ListRepliesAsync(
        Guid announcementId,
        CancellationToken cancellationToken = default) =>
        await dbContext.Replies
            .AsNoTracking()
            .Where(reply => reply.AnnouncementId == announcementId)
            .OrderBy(reply => reply.PostedAt)
            .Select(reply => new AnnouncementReplyDto(
                reply.Id,
                reply.AnnouncementId,
                reply.AuthorUserId,
                reply.AuthorName,
                reply.Body,
                reply.PostedAt))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    private static IQueryable<AnnouncementDto> Project(IQueryable<Announcement> announcements) =>
        announcements.Select(announcement => new AnnouncementDto(
            announcement.Id,
            announcement.AuthorUserId,
            announcement.AuthorName,
            announcement.Audience == AnnouncementAudience.School ? "School" : "SchoolClass",
            announcement.SchoolClassId,
            announcement.SchoolClassName,
            announcement.Title,
            announcement.Body,
            announcement.PublishedAt,
            announcement.PublishedAt.AddMinutes(Announcement.EditWindowMinutes),
            announcement.EditedAt,
            announcement.RecipientCount));
}
