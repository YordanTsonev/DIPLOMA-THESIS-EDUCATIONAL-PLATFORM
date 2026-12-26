using EduPlatform.BuildingBlocks.Application.Messaging;
using EduPlatform.BuildingBlocks.Domain;
using EduPlatform.Modules.Communication.Application.Abstractions;
using EduPlatform.Modules.Communication.Contracts;
using EduPlatform.Modules.Communication.Domain;
using EduPlatform.Modules.Identity.Contracts;
using EduPlatform.Modules.SchoolStructure.Contracts;

namespace EduPlatform.Modules.Communication.Application.UseCases;

public sealed record PublishAnnouncementCommand(
    Guid AuthorUserId,
    string AuthorRole,
    Guid? SchoolClassId,
    string Title,
    string Body) : ICommand<AnnouncementDto>;

public sealed record EditAnnouncementCommand(
    Guid AnnouncementId,
    Guid EditorUserId,
    string Title,
    string Body) : ICommand<AnnouncementDto>;

public sealed record ReplyToAnnouncementCommand(
    Guid AnnouncementId,
    Guid AuthorUserId,
    string AuthorRole,
    string Body) : ICommand<AnnouncementReplyDto>;

public sealed record DeleteAnnouncementCommand(Guid AnnouncementId, Guid RequesterUserId) : ICommand;

public sealed record DeleteReplyCommand(Guid AnnouncementId, Guid ReplyId, Guid RequesterUserId) : ICommand;

public sealed record ListRepliesQuery(Guid AnnouncementId, Guid CallerUserId, string CallerRole)
    : IQuery<IReadOnlyList<AnnouncementReplyDto>>;

public sealed record ListAnnouncementsQuery(Guid CallerUserId, string CallerRole)
    : IQuery<IReadOnlyList<AnnouncementDto>>;

public sealed record GetAnnouncementQuery(Guid AnnouncementId, Guid CallerUserId, string CallerRole)
    : IQuery<AnnouncementDto>;

public sealed record ListAnnouncementTargetsQuery(Guid CallerUserId, string CallerRole)
    : IQuery<IReadOnlyList<AnnouncementTargetDto>>;

public sealed class PublishAnnouncementHandler(
    IAnnouncementRepository repository,
    IAnnouncementReadStore readStore,
    ISchoolDirectory directory,
    IUserDirectory users) : ICommandHandler<PublishAnnouncementCommand, AnnouncementDto>
{
    public async Task<AnnouncementDto> HandleAsync(
        PublishAnnouncementCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (!Audiences.MayPublish(command.AuthorRole))
        {
            throw new ForbiddenException("Only a teacher or an administrator may publish an announcement.");
        }

        var author = await users.FindByIdAsync(command.AuthorUserId, cancellationToken).ConfigureAwait(false)
            ?? throw new DomainException("The author was not found.");

        var announcement = command.SchoolClassId is { } schoolClassId
            ? await ForClassAsync(command, author, schoolClassId, cancellationToken).ConfigureAwait(false)
            : Announcement.ForSchool(command.AuthorUserId, author.FullName, command.Title, command.Body);

        var students = announcement.SchoolClassId is { } classId
            ? (await directory.ListClassStudentsAsync(classId, cancellationToken).ConfigureAwait(false))
                .Select(student => student.StudentUserId)
                .ToList()
            : [.. await directory.ListStudentIdsOfSchoolAsync(1, cancellationToken).ConfigureAwait(false)];

        var parents = await directory
            .ListParentIdsOfStudentsAsync(students, cancellationToken)
            .ConfigureAwait(false);

        var recipients = students.Union(parents).Where(id => id != command.AuthorUserId).ToList();

        announcement.RecordDelivery(recipients.Count);
        repository.Add(announcement);

        foreach (var recipient in recipients)
        {
            repository.EnqueueNotification(
                recipient,
                "Announcement",
                announcement.Title,
                $"{announcement.AuthorName} · {Audiences.Describe(announcement)}",
                $"/announcements/{announcement.Id}");
        }

        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return await readStore.FindAsync(announcement.Id, cancellationToken).ConfigureAwait(false)
            ?? throw new DomainException("The announcement was not stored.");
    }

    private async Task<Announcement> ForClassAsync(
        PublishAnnouncementCommand command,
        UserDto author,
        Guid schoolClassId,
        CancellationToken cancellationToken)
    {
        var schoolClass = await directory.FindClassAsync(schoolClassId, cancellationToken).ConfigureAwait(false)
            ?? throw new DomainException("The class was not found.");

        return Announcement.ForClass(
            command.AuthorUserId,
            author.FullName,
            schoolClassId,
            schoolClass.DisplayName,
            command.Title,
            command.Body);
    }
}

public sealed class EditAnnouncementHandler(
    IAnnouncementRepository repository,
    IAnnouncementReadStore readStore) : ICommandHandler<EditAnnouncementCommand, AnnouncementDto>
{
    public async Task<AnnouncementDto> HandleAsync(
        EditAnnouncementCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var announcement = await repository
            .FindAsync(command.AnnouncementId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new DomainException("The announcement was not found.");

        announcement.Edit(command.EditorUserId, command.Title, command.Body, DateTimeOffset.UtcNow);

        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return await readStore.FindAsync(announcement.Id, cancellationToken).ConfigureAwait(false)
            ?? throw new DomainException("The announcement was not stored.");
    }
}

public sealed class ReplyToAnnouncementHandler(
    IAnnouncementRepository repository,
    IAnnouncementReadStore readStore,
    IUserDirectory users,
    ISchoolDirectory directory) : ICommandHandler<ReplyToAnnouncementCommand, AnnouncementReplyDto>
{
    public async Task<AnnouncementReplyDto> HandleAsync(
        ReplyToAnnouncementCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var announcement = await repository
            .FindAsync(command.AnnouncementId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new DomainException("The announcement was not found.");

        await Audiences
            .EnsureMaySeeAsync(directory, announcement, command.AuthorUserId, command.AuthorRole, cancellationToken)
            .ConfigureAwait(false);

        var author = await users.FindByIdAsync(command.AuthorUserId, cancellationToken).ConfigureAwait(false)
            ?? throw new DomainException("The author was not found.");

        var reply = announcement.Reply(command.AuthorUserId, author.FullName, command.Body);

        foreach (var listener in Audiences.ListenersOf(announcement, command.AuthorUserId))
        {
            repository.EnqueueNotification(
                listener,
                "Announcement",
                $"Отговор от {author.FullName}",
                announcement.Title,
                $"/announcements/{announcement.Id}");
        }

        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var replies = await readStore
            .ListRepliesAsync(announcement.Id, cancellationToken)
            .ConfigureAwait(false);

        return replies.First(item => item.Id == reply.Id);
    }
}

public sealed class DeleteAnnouncementHandler(
    IAnnouncementRepository repository) : CommandHandler<DeleteAnnouncementCommand>
{
    protected override async Task HandleCoreAsync(
        DeleteAnnouncementCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var announcement = await repository
            .FindAsync(command.AnnouncementId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new DomainException("The announcement was not found.");

        announcement.EnsureMayDelete(command.RequesterUserId);

        repository.Remove(announcement);

        await repository
            .DiscardPendingNotificationsAsync($"/announcements/{announcement.Id}", cancellationToken)
            .ConfigureAwait(false);

        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}

public sealed class DeleteReplyHandler(
    IAnnouncementRepository repository) : CommandHandler<DeleteReplyCommand>
{
    protected override async Task HandleCoreAsync(
        DeleteReplyCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var announcement = await repository
            .FindAsync(command.AnnouncementId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new DomainException("The announcement was not found.");

        announcement.RemoveReply(command.ReplyId, command.RequesterUserId);

        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}

public sealed class ListRepliesHandler(
    IAnnouncementReadStore readStore,
    ISchoolDirectory directory) : IQueryHandler<ListRepliesQuery, IReadOnlyList<AnnouncementReplyDto>>
{
    public async Task<IReadOnlyList<AnnouncementReplyDto>> HandleAsync(
        ListRepliesQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var announcement = await readStore
            .FindAsync(query.AnnouncementId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new DomainException("The announcement was not found.");

        await Audiences
            .EnsureMaySeeAsync(directory, announcement, query.CallerUserId, query.CallerRole, cancellationToken)
            .ConfigureAwait(false);

        return await readStore.ListRepliesAsync(query.AnnouncementId, cancellationToken).ConfigureAwait(false);
    }
}

public sealed class ListAnnouncementsHandler(
    IAnnouncementReadStore readStore,
    ISchoolDirectory directory) : IQueryHandler<ListAnnouncementsQuery, IReadOnlyList<AnnouncementDto>>
{
    public async Task<IReadOnlyList<AnnouncementDto>> HandleAsync(
        ListAnnouncementsQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (Audiences.MayPublish(query.CallerRole))
        {
            return await readStore.ListAsync([], true, cancellationToken).ConfigureAwait(false);
        }

        var classes = await Audiences
            .ClassesOfAsync(directory, query.CallerUserId, query.CallerRole, cancellationToken)
            .ConfigureAwait(false);

        return await readStore.ListAsync(classes, false, cancellationToken).ConfigureAwait(false);
    }
}

public sealed class GetAnnouncementHandler(
    IAnnouncementReadStore readStore,
    ISchoolDirectory directory) : IQueryHandler<GetAnnouncementQuery, AnnouncementDto>
{
    public async Task<AnnouncementDto> HandleAsync(
        GetAnnouncementQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var announcement = await readStore.FindAsync(query.AnnouncementId, cancellationToken).ConfigureAwait(false)
            ?? throw new DomainException("The announcement was not found.");

        if (Audiences.MayPublish(query.CallerRole) || announcement.SchoolClassId is null)
        {
            return announcement;
        }

        var classes = await Audiences
            .ClassesOfAsync(directory, query.CallerUserId, query.CallerRole, cancellationToken)
            .ConfigureAwait(false);

        return classes.Contains(announcement.SchoolClassId.Value)
            ? announcement
            : throw new ForbiddenException("This announcement is not yours to read.");
    }
}

public sealed class ListAnnouncementTargetsHandler(ISchoolDirectory directory)
    : IQueryHandler<ListAnnouncementTargetsQuery, IReadOnlyList<AnnouncementTargetDto>>
{
    public async Task<IReadOnlyList<AnnouncementTargetDto>> HandleAsync(
        ListAnnouncementTargetsQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (!Audiences.MayPublish(query.CallerRole))
        {
            throw new ForbiddenException("Only a teacher or an administrator may publish an announcement.");
        }

        var every = await directory.ListClassesAsync(null, cancellationToken).ConfigureAwait(false);

        return
        [
            .. every
                .Select(schoolClass => new AnnouncementTargetDto(schoolClass.Id, schoolClass.DisplayName))
                .OrderBy(target => target.DisplayName, StringComparer.Ordinal),
        ];
    }
}

internal static class Audiences
{
    internal static bool MayPublish(string role) =>
        string.Equals(role, "Admin", StringComparison.Ordinal)
        || string.Equals(role, "Teacher", StringComparison.Ordinal);

    internal static IEnumerable<Guid> ListenersOf(Announcement announcement, Guid writerUserId) =>
        announcement.Replies
            .Select(reply => reply.AuthorUserId)
            .Append(announcement.AuthorUserId)
            .Distinct()
            .Where(listener => listener != writerUserId);

    internal static async Task EnsureMaySeeAsync(
        ISchoolDirectory directory,
        AnnouncementDto announcement,
        Guid callerUserId,
        string callerRole,
        CancellationToken cancellationToken)
    {
        if (MayPublish(callerRole) || announcement.SchoolClassId is null)
        {
            return;
        }

        var classes = await ClassesOfAsync(directory, callerUserId, callerRole, cancellationToken)
            .ConfigureAwait(false);

        if (!classes.Contains(announcement.SchoolClassId.Value))
        {
            throw new ForbiddenException("This announcement is not yours to read.");
        }
    }

    internal static async Task EnsureMaySeeAsync(
        ISchoolDirectory directory,
        Announcement announcement,
        Guid callerUserId,
        string callerRole,
        CancellationToken cancellationToken)
    {
        if (MayPublish(callerRole) || announcement.SchoolClassId is null)
        {
            return;
        }

        var classes = await ClassesOfAsync(directory, callerUserId, callerRole, cancellationToken)
            .ConfigureAwait(false);

        if (!classes.Contains(announcement.SchoolClassId.Value))
        {
            throw new ForbiddenException("This announcement is not yours to read.");
        }
    }

    internal static string Describe(Announcement announcement) =>
        announcement.SchoolClassName ?? "До цялото училище";

    internal static async Task<HashSet<Guid>> ClassesOfAsync(
        ISchoolDirectory directory,
        Guid userId,
        string role,
        CancellationToken cancellationToken)
    {
        if (string.Equals(role, "Parent", StringComparison.Ordinal))
        {
            var children = await directory.ListChildrenAsync(userId, cancellationToken).ConfigureAwait(false);

            return
            [
                .. children
                    .Where(child => child.SchoolClassId is not null)
                    .Select(child => child.SchoolClassId!.Value),
            ];
        }

        var own = await directory.FindClassOfStudentAsync(userId, cancellationToken).ConfigureAwait(false);

        return own is null ? [] : [own.Value];
    }
}
