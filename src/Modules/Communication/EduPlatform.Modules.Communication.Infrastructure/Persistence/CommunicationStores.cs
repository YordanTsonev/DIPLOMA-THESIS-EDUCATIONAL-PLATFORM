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
    public async Task<AnnouncementDto?> FindAsync(
        Guid announcementId,
        CancellationToken cancellationToken = default)
    {
        var found = await dbContext.Announcements
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == announcementId, cancellationToken)
            .ConfigureAwait(false);

        return found is null ? null : Project(found);
    }

    public async Task<IReadOnlyList<AnnouncementDto>> ListAsync(
        AnnouncementViewer viewer,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(viewer);

        var classes = viewer.SchoolClassIds.ToList();
        var students = viewer.StudentUserIds.ToList();
        var staff = viewer.Role is "Admin" or "Teacher";
        var family = viewer.Role is "Student" or "Parent";

        var query = dbContext.Announcements
            .AsNoTracking()
            .Where(announcement =>
                announcement.AuthorUserId == viewer.UserId
                || announcement.Audience == AnnouncementAudience.School
                || (announcement.Audience == AnnouncementAudience.Teachers && staff)
                || (announcement.Audience == AnnouncementAudience.Students && family)
                || (announcement.Audience == AnnouncementAudience.SchoolClass
                    && (staff || classes.Contains(announcement.SchoolClassId!.Value)))
                || (announcement.Audience == AnnouncementAudience.Teacher
                    && announcement.RecipientUserId == viewer.UserId)
                || (announcement.Audience == AnnouncementAudience.Student
                    && (announcement.RecipientUserId == viewer.UserId
                        || students.Contains(announcement.RecipientUserId!.Value))));

        var rows = await query
            .OrderByDescending(announcement => announcement.PublishedAt)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return [.. rows.Select(Project)];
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

    private static AnnouncementDto Project(Announcement announcement) =>
        new(
            announcement.Id,
            announcement.AuthorUserId,
            announcement.AuthorName,
            announcement.Audience.ToString(),
            announcement.SchoolClassId,
            announcement.SchoolClassName,
            announcement.RecipientUserId,
            announcement.RecipientName,
            announcement.Title,
            announcement.Body,
            announcement.PublishedAt,
            announcement.PublishedAt.AddMinutes(Announcement.EditWindowMinutes),
            announcement.EditedAt,
            announcement.RecipientCount);
}
