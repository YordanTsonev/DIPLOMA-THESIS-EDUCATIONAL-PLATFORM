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
    AnnouncementAudience Audience,
    Guid? SchoolClassId,
    Guid? RecipientUserId,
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
    : IQuery<AnnouncementTargetsDto>;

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

        if (!Audiences.MayPublishTo(command.AuthorRole, command.Audience))
        {
            throw new ForbiddenException("You may not write to this audience.");
        }

        var author = await users.FindByIdAsync(command.AuthorUserId, cancellationToken).ConfigureAwait(false)
            ?? throw new DomainException("The author was not found.");

        var announcement = await BuildAsync(command, author.FullName, cancellationToken).ConfigureAwait(false);
        var recipients = await RecipientsOfAsync(command, announcement, cancellationToken).ConfigureAwait(false);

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

    private async Task<Announcement> BuildAsync(
        PublishAnnouncementCommand command,
        string authorName,
        CancellationToken cancellationToken)
    {
        if (command.Audience == AnnouncementAudience.SchoolClass)
        {
            var schoolClassId = command.SchoolClassId
                ?? throw new DomainException("A class is required.");

            var schoolClass = await directory.FindClassAsync(schoolClassId, cancellationToken).ConfigureAwait(false)
                ?? throw new DomainException("The class was not found.");

            return Announcement.ForClass(
                command.AuthorUserId,
                authorName,
                schoolClassId,
                schoolClass.DisplayName,
                command.Title,
                command.Body);
        }

        if (command.Audience is AnnouncementAudience.Teacher or AnnouncementAudience.Student)
        {
            var recipientUserId = command.RecipientUserId
                ?? throw new DomainException("A recipient is required.");

            var recipient = await users.FindByIdAsync(recipientUserId, cancellationToken).ConfigureAwait(false)
                ?? throw new DomainException("The recipient was not found.");

            var expected = command.Audience == AnnouncementAudience.Teacher ? "Teacher" : "Student";

            if (!string.Equals(recipient.Role, expected, StringComparison.Ordinal))
            {
                throw new DomainException("The recipient does not have the expected role.");
            }

            return Announcement.ForPerson(
                command.AuthorUserId,
                authorName,
                command.Audience,
                recipientUserId,
                recipient.FullName,
                command.Title,
                command.Body);
        }

        return Announcement.ForEveryone(
            command.AuthorUserId,
            authorName,
            command.Audience,
            command.Title,
            command.Body);
    }

    private async Task<IReadOnlyList<Guid>> RecipientsOfAsync(
        PublishAnnouncementCommand command,
        Announcement announcement,
        CancellationToken cancellationToken)
    {
        if (announcement.Audience == AnnouncementAudience.Teachers)
        {
            var teachers = await users.ListByRoleAsync("Teacher", cancellationToken).ConfigureAwait(false);

            return [.. teachers.Select(teacher => teacher.Id).Where(id => id != command.AuthorUserId)];
        }

        if (announcement.Audience is AnnouncementAudience.Teacher)
        {
            return announcement.RecipientUserId is { } only && only != command.AuthorUserId ? [only] : [];
        }

        var students = announcement.Audience switch
        {
            AnnouncementAudience.SchoolClass =>
                (await directory
                    .ListClassStudentsAsync(announcement.SchoolClassId!.Value, cancellationToken)
                    .ConfigureAwait(false))
                .Select(student => student.StudentUserId)
                .ToList(),
            AnnouncementAudience.Student => [announcement.RecipientUserId!.Value],
            _ => [.. await directory.ListStudentIdsOfSchoolAsync(1, cancellationToken).ConfigureAwait(false)],
        };

        var parents = await directory
            .ListParentIdsOfStudentsAsync(students, cancellationToken)
            .ConfigureAwait(false);

        return [.. students.Union(parents).Where(id => id != command.AuthorUserId)];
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

        var viewer = await Audiences
            .ViewerOfAsync(directory, query.CallerUserId, query.CallerRole, cancellationToken)
            .ConfigureAwait(false);

        return await readStore.ListAsync(viewer, cancellationToken).ConfigureAwait(false);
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

        await Audiences
            .EnsureMaySeeAsync(directory, announcement, query.CallerUserId, query.CallerRole, cancellationToken)
            .ConfigureAwait(false);

        return announcement;
    }
}

public sealed class ListAnnouncementTargetsHandler(
    ISchoolDirectory directory,
    IUserDirectory users) : IQueryHandler<ListAnnouncementTargetsQuery, AnnouncementTargetsDto>
{
    public async Task<AnnouncementTargetsDto> HandleAsync(
        ListAnnouncementTargetsQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var allowed = Audiences.AllowedFor(query.CallerRole);

        if (allowed.Count == 0)
        {
            throw new ForbiddenException("You may not write an announcement.");
        }

        var teachers = await users.ListByRoleAsync("Teacher", cancellationToken).ConfigureAwait(false);

        var classes = allowed.Contains(nameof(AnnouncementAudience.SchoolClass))
            ? await directory.ListClassesAsync(null, cancellationToken).ConfigureAwait(false)
            : [];

        return new AnnouncementTargetsDto(
            allowed,
            [
                .. classes
                    .Select(schoolClass => new AnnouncementTargetDto(schoolClass.Id, schoolClass.DisplayName))
                    .OrderBy(target => target.DisplayName, StringComparer.Ordinal),
            ],
            [
                .. teachers
                    .Where(teacher => teacher.Id != query.CallerUserId)
                    .Select(teacher => new AnnouncementPersonDto(teacher.Id, teacher.FullName))
                    .OrderBy(person => person.FullName, StringComparer.Ordinal),
            ]);
    }
}

internal static class Audiences
{
    private static readonly string[] Staff =
    [
        nameof(AnnouncementAudience.School),
        nameof(AnnouncementAudience.SchoolClass),
        nameof(AnnouncementAudience.Teachers),
        nameof(AnnouncementAudience.Students),
        nameof(AnnouncementAudience.Teacher),
        nameof(AnnouncementAudience.Student),
    ];

    private static readonly string[] Family =
    [
        nameof(AnnouncementAudience.Teachers),
        nameof(AnnouncementAudience.Teacher),
    ];

    internal static IReadOnlyList<string> AllowedFor(string role) => role switch
    {
        "Admin" or "Teacher" => Staff,
        "Student" or "Parent" => Family,
        _ => [],
    };

    internal static bool MayPublishTo(string role, AnnouncementAudience audience) =>
        AllowedFor(role).Contains(audience.ToString(), StringComparer.Ordinal);

    internal static IEnumerable<Guid> ListenersOf(Announcement announcement, Guid writerUserId) =>
        announcement.Replies
            .Select(reply => reply.AuthorUserId)
            .Append(announcement.AuthorUserId)
            .Distinct()
            .Where(listener => listener != writerUserId);

    internal static string Describe(Announcement announcement) => announcement.Audience switch
    {
        AnnouncementAudience.SchoolClass => announcement.SchoolClassName ?? "До класа",
        AnnouncementAudience.Teachers => "До всички учители",
        AnnouncementAudience.Students => "До всички ученици",
        AnnouncementAudience.Teacher or AnnouncementAudience.Student =>
            $"Лично до {announcement.RecipientName}",
        _ => "До цялото училище",
    };

    internal static async Task EnsureMaySeeAsync(
        ISchoolDirectory directory,
        AnnouncementDto announcement,
        Guid callerUserId,
        string callerRole,
        CancellationToken cancellationToken)
    {
        var viewer = await ViewerOfAsync(directory, callerUserId, callerRole, cancellationToken)
            .ConfigureAwait(false);

        if (!MaySee(viewer, announcement.AuthorUserId, announcement.Audience, announcement.SchoolClassId, announcement.RecipientUserId))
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
        var viewer = await ViewerOfAsync(directory, callerUserId, callerRole, cancellationToken)
            .ConfigureAwait(false);

        if (!MaySee(
            viewer,
            announcement.AuthorUserId,
            announcement.Audience.ToString(),
            announcement.SchoolClassId,
            announcement.RecipientUserId))
        {
            throw new ForbiddenException("This announcement is not yours to read.");
        }
    }

    internal static async Task<AnnouncementViewer> ViewerOfAsync(
        ISchoolDirectory directory,
        Guid userId,
        string role,
        CancellationToken cancellationToken)
    {
        if (string.Equals(role, "Parent", StringComparison.Ordinal))
        {
            var children = await directory.ListChildrenAsync(userId, cancellationToken).ConfigureAwait(false);

            return new AnnouncementViewer(
                userId,
                role,
                [.. children.Where(child => child.SchoolClassId is not null).Select(child => child.SchoolClassId!.Value)],
                [.. children.Select(child => child.StudentUserId)]);
        }

        if (string.Equals(role, "Student", StringComparison.Ordinal))
        {
            var own = await directory.FindClassOfStudentAsync(userId, cancellationToken).ConfigureAwait(false);

            return new AnnouncementViewer(userId, role, own is null ? [] : [own.Value], [userId]);
        }

        return new AnnouncementViewer(userId, role, [], []);
    }

    private static bool MaySee(
        AnnouncementViewer viewer,
        Guid authorUserId,
        string audience,
        Guid? schoolClassId,
        Guid? recipientUserId)
    {
        if (authorUserId == viewer.UserId || audience == nameof(AnnouncementAudience.School))
        {
            return true;
        }

        var staff = viewer.Role is "Admin" or "Teacher";

        return audience switch
        {
            nameof(AnnouncementAudience.Teachers) => staff,
            nameof(AnnouncementAudience.Students) => viewer.Role is "Student" or "Parent",
            nameof(AnnouncementAudience.SchoolClass) =>
                staff || (schoolClassId is { } id && viewer.SchoolClassIds.Contains(id)),
            nameof(AnnouncementAudience.Teacher) => recipientUserId == viewer.UserId,
            nameof(AnnouncementAudience.Student) =>
                recipientUserId == viewer.UserId
                || (recipientUserId is { } student && viewer.StudentUserIds.Contains(student)),
            _ => false,
        };
    }
}
