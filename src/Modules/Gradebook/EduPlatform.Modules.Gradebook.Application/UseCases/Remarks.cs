using EduPlatform.BuildingBlocks.Application.Messaging;
using EduPlatform.BuildingBlocks.Domain;
using EduPlatform.Modules.Gradebook.Application.Abstractions;
using EduPlatform.Modules.Gradebook.Contracts;
using EduPlatform.Modules.Gradebook.Domain;
using EduPlatform.Modules.Identity.Contracts;
using EduPlatform.Modules.SchoolStructure.Contracts;
using FluentValidation;

namespace EduPlatform.Modules.Gradebook.Application.UseCases;

public sealed record WriteRemarkCommand(
    Guid StudentUserId,
    Guid TeachingAssignmentId,
    RemarkKind Kind,
    string Text,
    Guid TeacherUserId) : ICommand<RemarkDto>;

public sealed record DeleteRemarkCommand(Guid RemarkId, Guid RequesterUserId, string RequesterRole) : ICommand;

public sealed record ListRemarksQuery(Guid TeachingAssignmentId) : IQuery<IReadOnlyList<RemarkDto>>;

public sealed record GetStudentRemarksQuery(Guid StudentUserId, Guid CallerUserId, string CallerRole)
    : IQuery<StudentRemarksDto>;

internal sealed class WriteRemarkValidator : AbstractValidator<WriteRemarkCommand>
{
    public WriteRemarkValidator()
    {
        RuleFor(command => command.StudentUserId).NotEmpty();
        RuleFor(command => command.TeachingAssignmentId).NotEmpty();
        RuleFor(command => command.Kind).IsInEnum();
        RuleFor(command => command.Text).NotEmpty().MaximumLength(Remark.MaxTextLength);
    }
}

internal sealed class WriteRemarkHandler(
    IGradebookRepository repository,
    IGradebookReadStore store,
    ISchoolDirectory school) : ICommandHandler<WriteRemarkCommand, RemarkDto>
{
    public async Task<RemarkDto> HandleAsync(WriteRemarkCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        await GiveGradeHandler
            .EnsureTeachesAsync(school, command.TeacherUserId, command.TeachingAssignmentId, cancellationToken)
            .ConfigureAwait(false);

        await GiveGradeHandler
            .EnsureEnrolledAsync(school, command.TeachingAssignmentId, command.StudentUserId, cancellationToken)
            .ConfigureAwait(false);

        var remark = Remark.Write(
            command.StudentUserId,
            command.TeachingAssignmentId,
            command.Kind,
            command.Text,
            command.TeacherUserId);

        repository.AddRemark(remark);

        var lesson = await school
            .FindAssignmentAsync(command.TeachingAssignmentId, cancellationToken)
            .ConfigureAwait(false);

        var recipients = await RecipientsOfAsync(school, command.StudentUserId, cancellationToken)
            .ConfigureAwait(false);

        foreach (var recipient in recipients)
        {
            repository.EnqueueNotification(
                recipient,
                "Remark",
                command.Kind == RemarkKind.Praise
                    ? $"Похвала по {lesson?.SubjectName}"
                    : $"Забележка по {lesson?.SubjectName}",
                remark.Text,
                "/remarks");
        }

        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var written = await store
            .ListRemarksAsync(command.TeachingAssignmentId, cancellationToken)
            .ConfigureAwait(false);

        return written.SingleOrDefault(item => item.Id == remark.Id)
            ?? throw new DomainException("The remark could not be read back.");
    }

    internal static async Task<IReadOnlyList<Guid>> RecipientsOfAsync(
        ISchoolDirectory school,
        Guid studentUserId,
        CancellationToken cancellationToken)
    {
        var parents = await school
            .ListParentIdsOfStudentsAsync([studentUserId], cancellationToken)
            .ConfigureAwait(false);

        return [studentUserId, .. parents];
    }
}

internal sealed class DeleteRemarkHandler(IGradebookRepository repository) : CommandHandler<DeleteRemarkCommand>
{
    protected override async Task HandleCoreAsync(
        DeleteRemarkCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var remark = await repository.FindRemarkAsync(command.RemarkId, cancellationToken).ConfigureAwait(false)
            ?? throw new DomainException("The remark was not found.");

        remark.EnsureMayDelete(command.RequesterUserId, command.RequesterRole);

        repository.RemoveRemark(remark);

        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}

internal sealed class ListRemarksHandler(IGradebookReadStore store)
    : IQueryHandler<ListRemarksQuery, IReadOnlyList<RemarkDto>>
{
    public Task<IReadOnlyList<RemarkDto>> HandleAsync(ListRemarksQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        return store.ListRemarksAsync(query.TeachingAssignmentId, cancellationToken);
    }
}

internal sealed class GetStudentRemarksHandler(
    IGradebookReadStore store,
    ISchoolDirectory school,
    IUserDirectory users) : IQueryHandler<GetStudentRemarksQuery, StudentRemarksDto>
{
    public async Task<StudentRemarksDto> HandleAsync(
        GetStudentRemarksQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        await EnsureMaySeeAsync(school, query, cancellationToken).ConfigureAwait(false);

        var assignments = await school
            .ListAssignmentsForUserAsync(query.StudentUserId, "Student", cancellationToken)
            .ConfigureAwait(false);

        var remarks = await store
            .ListRemarksForStudentAsync(query.StudentUserId, cancellationToken)
            .ConfigureAwait(false);

        var subjects = assignments.Select(assignment =>
        {
            var own = remarks.Where(item => item.TeachingAssignmentId == assignment.Id).ToList();

            return new SubjectRemarksDto(
                assignment.Id,
                assignment.SubjectName,
                assignment.TeacherName,
                own.Count(item => item.Kind == nameof(RemarkKind.Warning)),
                own.Count(item => item.Kind == nameof(RemarkKind.Praise)),
                own);
        }).ToList();

        var student = await users.FindByIdAsync(query.StudentUserId, cancellationToken).ConfigureAwait(false);

        return new StudentRemarksDto(query.StudentUserId, student?.FullName ?? string.Empty, subjects);
    }

    private static async Task EnsureMaySeeAsync(
        ISchoolDirectory school,
        GetStudentRemarksQuery query,
        CancellationToken cancellationToken)
    {
        if (query.CallerUserId == query.StudentUserId || query.CallerRole is "Admin" or "Teacher")
        {
            return;
        }

        if (query.CallerRole == "Parent")
        {
            var children = await school.ListChildrenAsync(query.CallerUserId, cancellationToken)
                .ConfigureAwait(false);

            if (children.Any(child => child.StudentUserId == query.StudentUserId))
            {
                return;
            }
        }

        throw new ForbiddenException("This student is not yours to see.");
    }
}
