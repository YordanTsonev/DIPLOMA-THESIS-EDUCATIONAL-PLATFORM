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

public sealed record ListAnnouncementsQuery(Guid CallerUserId, string CallerRole)
    : IQuery<IReadOnlyList<AnnouncementDto>>;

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
                "/announcements");
        }

        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var published = await readStore
            .ListAsync(announcement.SchoolClassId is null ? [] : [announcement.SchoolClassId.Value], true, cancellationToken)
            .ConfigureAwait(false);

        return published.First(item => item.Id == announcement.Id);
    }

    private async Task<Announcement> ForClassAsync(
        PublishAnnouncementCommand command,
        UserDto author,
        Guid schoolClassId,
        CancellationToken cancellationToken)
    {
        var schoolClass = await directory.FindClassAsync(schoolClassId, cancellationToken).ConfigureAwait(false)
            ?? throw new DomainException("The class was not found.");

        var allowed = await Audiences
            .ClassesOfAsync(directory, command.AuthorUserId, command.AuthorRole, cancellationToken)
            .ConfigureAwait(false);

        if (!Audiences.IsAdmin(command.AuthorRole) && !allowed.Contains(schoolClassId))
        {
            throw new ForbiddenException("This class is not yours to write to.");
        }

        return Announcement.ForClass(
            command.AuthorUserId,
            author.FullName,
            schoolClassId,
            schoolClass.DisplayName,
            command.Title,
            command.Body);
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

        if (Audiences.IsAdmin(query.CallerRole))
        {
            return await readStore.ListAsync([], true, cancellationToken).ConfigureAwait(false);
        }

        var classes = await Audiences
            .ClassesOfAsync(directory, query.CallerUserId, query.CallerRole, cancellationToken)
            .ConfigureAwait(false);

        return await readStore.ListAsync(classes, false, cancellationToken).ConfigureAwait(false);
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

        if (Audiences.IsAdmin(query.CallerRole))
        {
            var every = await directory.ListClassesAsync(null, cancellationToken).ConfigureAwait(false);

            return Sorted(every.Select(schoolClass =>
                new AnnouncementTargetDto(schoolClass.Id, schoolClass.DisplayName)));
        }

        var classes = await Audiences
            .ClassesOfAsync(directory, query.CallerUserId, query.CallerRole, cancellationToken)
            .ConfigureAwait(false);

        var targets = new List<AnnouncementTargetDto>();

        foreach (var schoolClassId in classes)
        {
            var schoolClass = await directory.FindClassAsync(schoolClassId, cancellationToken).ConfigureAwait(false);

            if (schoolClass is not null)
            {
                targets.Add(new AnnouncementTargetDto(schoolClass.Id, schoolClass.DisplayName));
            }
        }

        return Sorted(targets);
    }

    private static IReadOnlyList<AnnouncementTargetDto> Sorted(IEnumerable<AnnouncementTargetDto> targets)
    {
        return [.. targets.OrderBy(target => target.DisplayName, StringComparer.Ordinal)];
    }
}

internal static class Audiences
{
    internal static bool IsAdmin(string role) => string.Equals(role, "Admin", StringComparison.Ordinal);

    internal static bool MayPublish(string role) =>
        IsAdmin(role) || string.Equals(role, "Teacher", StringComparison.Ordinal);

    internal static string Describe(Announcement announcement) =>
        announcement.SchoolClassName ?? "До цялото училище";

    internal static async Task<HashSet<Guid>> ClassesOfAsync(
        ISchoolDirectory directory,
        Guid userId,
        string role,
        CancellationToken cancellationToken)
    {
        if (IsAdmin(role))
        {
            return [];
        }

        if (string.Equals(role, "Student", StringComparison.Ordinal))
        {
            var own = await directory.FindClassOfStudentAsync(userId, cancellationToken).ConfigureAwait(false);
            return own is null ? [] : [own.Value];
        }

        if (string.Equals(role, "Parent", StringComparison.Ordinal))
        {
            var children = await directory.ListChildrenAsync(userId, cancellationToken).ConfigureAwait(false);
            return [.. children.Where(child => child.SchoolClassId is not null).Select(child => child.SchoolClassId!.Value)];
        }

        var assignments = await directory
            .ListAssignmentsForUserAsync(userId, role, cancellationToken)
            .ConfigureAwait(false);

        var homeroom = await directory
            .ListHomeroomClassesOfTeacherAsync(userId, cancellationToken)
            .ConfigureAwait(false);

        return [.. assignments.Select(assignment => assignment.SchoolClassId).Union(homeroom.Select(own => own.Id))];
    }
}
