using EduPlatform.BuildingBlocks.Application.Abstractions;
using EduPlatform.BuildingBlocks.Application.Messaging;
using EduPlatform.BuildingBlocks.Domain;
using EduPlatform.Modules.Assessment.Contracts;
using EduPlatform.Modules.Gradebook.Contracts;
using EduPlatform.Modules.Homework.Application.Abstractions;
using EduPlatform.Modules.Homework.Contracts;
using EduPlatform.Modules.Homework.Domain;
using EduPlatform.Modules.SchoolStructure.Contracts;
using FluentValidation;
using Microsoft.Extensions.Logging;

namespace EduPlatform.Modules.Homework.Application.UseCases;

public sealed record ListAssignmentsForTeacherQuery(Guid TeacherUserId)
    : IQuery<IReadOnlyList<AssignmentDto>>;

internal sealed class ListAssignmentsForTeacherHandler(
    IHomeworkReadStore store,
    ISchoolDirectory school) : IQueryHandler<ListAssignmentsForTeacherQuery, IReadOnlyList<AssignmentDto>>
{
    public async Task<IReadOnlyList<AssignmentDto>> HandleAsync(
        ListAssignmentsForTeacherQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var assignments = await school
            .ListAssignmentsForUserAsync(query.TeacherUserId, "Teacher", cancellationToken)
            .ConfigureAwait(false);

        var ids = assignments.Select(item => item.Id).ToArray();

        return ids.Length == 0
            ? []
            : await store.ListAssignmentsAsync(ids, cancellationToken).ConfigureAwait(false);
    }
}

public sealed record ListSubmissionsQuery(Guid AssignmentId, Guid TeacherUserId)
    : IQuery<IReadOnlyList<HomeworkRosterRowDto>>;

internal sealed class ListSubmissionsHandler(
    IHomeworkRepository repository,
    IHomeworkReadStore store,
    ISchoolDirectory school) : IQueryHandler<ListSubmissionsQuery, IReadOnlyList<HomeworkRosterRowDto>>
{
    public async Task<IReadOnlyList<HomeworkRosterRowDto>> HandleAsync(
        ListSubmissionsQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var assignment = await repository.FindAssignmentAsync(query.AssignmentId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new DomainException("Homework assignment not found.");

        await EnsureTeachesAsync(school, query.TeacherUserId, assignment.TeachingAssignmentId, cancellationToken)
            .ConfigureAwait(false);

        var submissions = await store
            .ListSubmissionsAsync(query.AssignmentId, cancellationToken)
            .ConfigureAwait(false);

        var teaching = await school
            .FindAssignmentAsync(assignment.TeachingAssignmentId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new DomainException("Teaching assignment not found.");

        var students = await school
            .ListClassStudentsAsync(teaching.SchoolClassId, cancellationToken)
            .ConfigureAwait(false);

        var handed = submissions.ToDictionary(item => item.StudentUserId);

        return students
            .Select(student => new HomeworkRosterRowDto(
                student.StudentUserId,
                student.FullName,
                handed.GetValueOrDefault(student.StudentUserId)))
            .OrderBy(row => row.StudentName, StringComparer.CurrentCulture)
            .ToList();
    }

    internal static async Task EnsureTeachesAsync(
        ISchoolDirectory school,
        Guid teacherUserId,
        Guid teachingAssignmentId,
        CancellationToken cancellationToken)
    {
        var assignments = await school
            .ListAssignmentsForUserAsync(teacherUserId, "Teacher", cancellationToken)
            .ConfigureAwait(false);

        if (!assignments.Any(item => item.Id == teachingAssignmentId))
        {
            throw new ForbiddenException("You do not teach this subject to this class.");
        }
    }
}

public sealed record ListMyHomeworkQuery(Guid StudentUserId) : IQuery<IReadOnlyList<StudentAssignmentDto>>;

internal sealed class ListMyHomeworkHandler(
    IHomeworkReadStore store,
    ISchoolDirectory school) : IQueryHandler<ListMyHomeworkQuery, IReadOnlyList<StudentAssignmentDto>>
{
    public async Task<IReadOnlyList<StudentAssignmentDto>> HandleAsync(
        ListMyHomeworkQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var assignments = await school
            .ListAssignmentsForUserAsync(query.StudentUserId, "Student", cancellationToken)
            .ConfigureAwait(false);

        var ids = assignments.Select(item => item.Id).ToArray();

        return ids.Length == 0
            ? []
            : await store.ListForStudentAsync(ids, query.StudentUserId, cancellationToken).ConfigureAwait(false);
    }
}

public sealed record ListHomeworkOfChildQuery(Guid StudentUserId, Guid ParentUserId)
    : IQuery<IReadOnlyList<StudentAssignmentDto>>;

internal sealed class ListHomeworkOfChildHandler(
    IHomeworkReadStore store,
    ISchoolDirectory school) : IQueryHandler<ListHomeworkOfChildQuery, IReadOnlyList<StudentAssignmentDto>>
{
    public async Task<IReadOnlyList<StudentAssignmentDto>> HandleAsync(
        ListHomeworkOfChildQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var children = await school.ListChildrenAsync(query.ParentUserId, cancellationToken).ConfigureAwait(false);

        if (!children.Any(child => child.StudentUserId == query.StudentUserId))
        {
            throw new ForbiddenException("This student is not yours to see.");
        }

        var assignments = await school
            .ListAssignmentsForUserAsync(query.StudentUserId, "Student", cancellationToken)
            .ConfigureAwait(false);

        var ids = assignments.Select(item => item.Id).ToArray();

        return ids.Length == 0
            ? []
            : await store.ListForStudentAsync(ids, query.StudentUserId, cancellationToken).ConfigureAwait(false);
    }
}

public sealed record CreateAssignmentCommand(
    Guid TeachingAssignmentId,
    string Title,
    string? Description,
    DateOnly DueOn,
    bool IsGraded,
    Guid TeacherUserId,
    Guid? ExamId = null,
    Stream? Content = null,
    string? FileName = null,
    string? ContentType = null,
    long SizeBytes = 0) : ICommand<AssignmentDto>;

internal sealed class CreateAssignmentValidator : AbstractValidator<CreateAssignmentCommand>
{
    public CreateAssignmentValidator()
    {
        RuleFor(command => command.TeachingAssignmentId).NotEmpty();
        RuleFor(command => command.Title).NotEmpty().MaximumLength(Assignment.MaxTitleLength);
        RuleFor(command => command.Description).MaximumLength(Assignment.MaxDescriptionLength);
    }
}

internal sealed class CreateAssignmentHandler(
    IHomeworkRepository repository,
    IHomeworkReadStore store,
    ISchoolDirectory school,
    IFileStorage storage,
    IExamDirectory exams,
    ILogger<CreateAssignmentHandler> logger) : ICommandHandler<CreateAssignmentCommand, AssignmentDto>
{
    public async Task<AssignmentDto> HandleAsync(
        CreateAssignmentCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        await ListSubmissionsHandler
            .EnsureTeachesAsync(school, command.TeacherUserId, command.TeachingAssignmentId, cancellationToken)
            .ConfigureAwait(false);

        var assignment = Assignment.Create(
            command.TeachingAssignmentId,
            command.Title,
            command.Description,
            command.DueOn,
            command.IsGraded,
            command.TeacherUserId,
            DateOnly.FromDateTime(DateTime.UtcNow));

        if (command.ExamId is { } examId)
        {
            var exam = await exams.FindExamSummaryAsync(examId, cancellationToken).ConfigureAwait(false)
                ?? throw new DomainException("Test not found.");

            if (exam.TeachingAssignmentId != command.TeachingAssignmentId)
            {
                throw new DomainException("The test belongs to another subject or class.");
            }

            if (!exam.IsPublished)
            {
                throw new DomainException("Publish the test before setting it as homework.");
            }

            assignment.AttachExam(examId);
        }

        string? uploaded = null;

        if (command.Content is not null)
        {
            uploaded = await storage
                .SaveAsync(
                    StorageBuckets.Submissions,
                    command.Content,
                    command.FileName ?? string.Empty,
                    command.ContentType ?? string.Empty,
                    command.SizeBytes,
                    cancellationToken)
                .ConfigureAwait(false);

            assignment.Attach(uploaded, command.FileName, command.ContentType, command.SizeBytes);
        }

        repository.AddAssignment(assignment);

        var lesson = await school.FindAssignmentAsync(command.TeachingAssignmentId, cancellationToken)
            .ConfigureAwait(false);

        if (lesson is not null)
        {
            var students = await school
                .ListClassStudentsAsync(lesson.SchoolClassId, cancellationToken)
                .ConfigureAwait(false);

            foreach (var student in students)
            {
                repository.EnqueueNotification(
                    student.StudentUserId,
                    command.ExamId is null ? "Homework" : "Exam",
                    $"Ново домашно по {lesson.SubjectName}",
                    $"{assignment.Title} · до {assignment.DueOn:dd.MM}",
                    "/student/homework");
            }
        }

        try
        {
            await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            await OrphanFiles.DiscardAsync(storage, logger, uploaded, cancellationToken).ConfigureAwait(false);
            throw;
        }

        var created = await store
            .ListAssignmentsAsync([command.TeachingAssignmentId], cancellationToken)
            .ConfigureAwait(false);

        return created.SingleOrDefault(item => item.Id == assignment.Id)
            ?? throw new DomainException("The assignment could not be read back.");
    }
}

public sealed record DeleteAssignmentCommand(Guid AssignmentId, Guid TeacherUserId) : ICommand;

internal sealed class DeleteAssignmentHandler(
    IHomeworkRepository repository,
    ISchoolDirectory school) : CommandHandler<DeleteAssignmentCommand>
{
    protected override async Task HandleCoreAsync(
        DeleteAssignmentCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var assignment = await repository.FindAssignmentAsync(command.AssignmentId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new DomainException("Homework assignment not found.");

        await ListSubmissionsHandler
            .EnsureTeachesAsync(school, command.TeacherUserId, assignment.TeachingAssignmentId, cancellationToken)
            .ConfigureAwait(false);

        repository.RemoveAssignment(assignment);
        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}

public sealed record SubmitHomeworkCommand(
    Guid AssignmentId,
    Guid StudentUserId,
    string Text,
    Stream? Content = null,
    string? FileName = null,
    string? ContentType = null,
    long SizeBytes = 0) : ICommand<SubmissionDto>;

internal sealed class SubmitHomeworkValidator : AbstractValidator<SubmitHomeworkCommand>
{
    public SubmitHomeworkValidator()
    {
        RuleFor(command => command.AssignmentId).NotEmpty();
        RuleFor(command => command.Text).MaximumLength(Submission.MaxTextLength);
    }
}

internal sealed class SubmitHomeworkHandler(
    IHomeworkRepository repository,
    IHomeworkReadStore store,
    ISchoolDirectory school,
    IFileStorage storage,
    ILogger<SubmitHomeworkHandler> logger) : ICommandHandler<SubmitHomeworkCommand, SubmissionDto>
{
    public async Task<SubmissionDto> HandleAsync(
        SubmitHomeworkCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var assignment = await repository.FindAssignmentAsync(command.AssignmentId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new DomainException("Homework assignment not found.");

        var enrolled = await school
            .ListAssignmentsForUserAsync(command.StudentUserId, "Student", cancellationToken)
            .ConfigureAwait(false);

        if (!enrolled.Any(item => item.Id == assignment.TeachingAssignmentId))
        {
            throw new ForbiddenException("This homework was not set for your class.");
        }

        if (assignment.IsExam)
        {
            throw new DomainException("This homework is solved by taking its test.");
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var existing = await repository
            .FindSubmissionOfStudentAsync(command.AssignmentId, command.StudentUserId, cancellationToken)
            .ConfigureAwait(false);

        var keeps = command.Content is not null || existing?.HasAttachment == true;

        Submission submission;

        if (existing is null)
        {
            submission = Submission.Create(
                command.AssignmentId, command.StudentUserId, command.Text, keeps, assignment.DueOn, today);

            repository.AddSubmission(submission);
        }
        else
        {
            existing.Replace(command.Text, keeps, assignment.DueOn, today);
            submission = existing;
        }

        string? replaced = null;
        string? uploaded = null;

        if (command.Content is not null)
        {
            replaced = submission.DetachFile();

            uploaded = await storage
                .SaveAsync(
                    StorageBuckets.Submissions,
                    command.Content,
                    command.FileName ?? string.Empty,
                    command.ContentType ?? string.Empty,
                    command.SizeBytes,
                    cancellationToken)
                .ConfigureAwait(false);

            submission.Attach(uploaded, command.FileName, command.ContentType, command.SizeBytes);
        }

        try
        {
            await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            await OrphanFiles.DiscardAsync(storage, logger, uploaded, cancellationToken).ConfigureAwait(false);
            throw;
        }

        await OrphanFiles.DiscardAsync(storage, logger, replaced, cancellationToken).ConfigureAwait(false);

        return await store.FindSubmissionAsync(submission.Id, cancellationToken).ConfigureAwait(false)
            ?? throw new DomainException("The submission could not be read back.");
    }
}

public sealed record WithdrawSubmissionCommand(Guid AssignmentId, Guid StudentUserId) : ICommand;

internal sealed class WithdrawSubmissionValidator : AbstractValidator<WithdrawSubmissionCommand>
{
    public WithdrawSubmissionValidator()
    {
        RuleFor(command => command.AssignmentId).NotEmpty();
        RuleFor(command => command.StudentUserId).NotEmpty();
    }
}

internal sealed class WithdrawSubmissionHandler(
    IHomeworkRepository repository,
    IFileStorage storage,
    ILogger<WithdrawSubmissionHandler> logger) : CommandHandler<WithdrawSubmissionCommand>
{
    protected override async Task HandleCoreAsync(
        WithdrawSubmissionCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var assignment = await repository.FindAssignmentAsync(command.AssignmentId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new DomainException("Homework assignment not found.");

        var submission = await repository
            .FindSubmissionOfStudentAsync(command.AssignmentId, command.StudentUserId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new DomainException("You have not handed in this homework.");

        if (submission.Origin != SubmissionOrigin.Student)
        {
            throw new DomainException("This homework was handed in by its test.");
        }

        if (submission.IsReviewed)
        {
            throw new DomainException("The teacher has already checked this homework.");
        }

        if (DateOnly.FromDateTime(DateTime.UtcNow) > assignment.DueOn)
        {
            throw new DomainException("The deadline has passed.");
        }

        var stored = submission.DetachFile();

        repository.RemoveSubmission(submission);
        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        await OrphanFiles.DiscardAsync(storage, logger, stored, cancellationToken).ConfigureAwait(false);
    }
}

public sealed record ReviewSubmissionCommand(
    Guid AssignmentId,
    Guid StudentUserId,
    decimal? Mark,
    string? Feedback,
    Guid TeacherUserId) : ICommand<SubmissionDto>;

internal sealed class ReviewSubmissionValidator : AbstractValidator<ReviewSubmissionCommand>
{
    public ReviewSubmissionValidator()
    {
        RuleFor(command => command.AssignmentId).NotEmpty();
        RuleFor(command => command.StudentUserId).NotEmpty();
        RuleFor(command => command.Feedback).MaximumLength(Submission.MaxFeedbackLength);
        RuleFor(command => command.Mark)
            .InclusiveBetween(Submission.MinMark, Submission.MaxMark)
            .When(command => command.Mark is not null);
    }
}

internal sealed class ReviewSubmissionHandler(
    IHomeworkRepository repository,
    IHomeworkReadStore store,
    ISchoolDirectory school,
    IGradebookWriter gradebook) : ICommandHandler<ReviewSubmissionCommand, SubmissionDto>
{
    public async Task<SubmissionDto> HandleAsync(
        ReviewSubmissionCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var assignment = await repository.FindAssignmentAsync(command.AssignmentId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new DomainException("Homework assignment not found.");

        await ListSubmissionsHandler
            .EnsureTeachesAsync(school, command.TeacherUserId, assignment.TeachingAssignmentId, cancellationToken)
            .ConfigureAwait(false);

        if (assignment.IsExam)
        {
            throw new DomainException("This homework is graded by its test.");
        }

        var submission = await repository
            .FindSubmissionOfStudentAsync(command.AssignmentId, command.StudentUserId, cancellationToken)
            .ConfigureAwait(false);

        if (submission is null)
        {
            submission = Submission.Missing(command.AssignmentId, command.StudentUserId);
            repository.AddSubmission(submission);
        }

        submission.Review(command.Mark, command.Feedback, command.TeacherUserId, assignment.IsGraded);

        Guid? superseded = null;

        if (submission.Mark is { } mark)
        {
            superseded = submission.GradeId;

            var grade = await gradebook.GiveHomeworkGradeAsync(
                    submission.StudentUserId,
                    assignment.TeachingAssignmentId,
                    mark,
                    command.TeacherUserId,
                    assignment.Title,
                    cancellationToken)
                .ConfigureAwait(false);

            submission.AttachGrade(grade.Id);
        }

        var lesson = await school
            .FindAssignmentAsync(assignment.TeachingAssignmentId, cancellationToken)
            .ConfigureAwait(false);

        repository.EnqueueNotification(
            submission.StudentUserId,
            "Homework",
            command.Mark is null
                ? $"Коментар по домашното по {lesson?.SubjectName}"
                : $"Проверено домашно по {lesson?.SubjectName}",
            command.Mark is { } value
                ? $"{assignment.Title} · оценка {value:0.##}"
                : $"{assignment.Title} · {Shorten(submission.Feedback)}",
            "/student/homework");

        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        if (superseded is { } old)
        {
            await gradebook.RemoveGradeAsync(old, cancellationToken).ConfigureAwait(false);
        }

        return await store.FindSubmissionAsync(submission.Id, cancellationToken).ConfigureAwait(false)
            ?? throw new DomainException("The submission could not be read back.");
    }

    private static string Shorten(string? feedback)
    {
        var text = feedback?.Trim();

        if (string.IsNullOrEmpty(text))
        {
            return "вижте бележката";
        }

        return text.Length <= 80 ? text : string.Concat(text.AsSpan(0, 79), "…");
    }
}

public sealed record HomeworkFileDto(Stream Content, string FileName, string ContentType);

public sealed record DownloadAssignmentFileQuery(Guid AssignmentId, Guid UserId, string Role)
    : IQuery<HomeworkFileDto>;

internal sealed class DownloadAssignmentFileHandler(
    IHomeworkRepository repository,
    ISchoolDirectory school,
    IFileStorage storage) : IQueryHandler<DownloadAssignmentFileQuery, HomeworkFileDto>
{
    public async Task<HomeworkFileDto> HandleAsync(
        DownloadAssignmentFileQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var assignment = await repository.FindAssignmentAsync(query.AssignmentId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new DomainException("Homework assignment not found.");

        if (assignment.StorageKey is not { } key)
        {
            throw new DomainException("This homework has no attachment.");
        }

        await EnsureSeesAsync(school, query.UserId, query.Role, assignment.TeachingAssignmentId, cancellationToken)
            .ConfigureAwait(false);

        var content = await storage.OpenAsync(StorageBuckets.Submissions, key, cancellationToken)
            .ConfigureAwait(false);

        return new HomeworkFileDto(
            content,
            assignment.FileName ?? "attachment",
            assignment.ContentType ?? "application/octet-stream");
    }

    internal static async Task EnsureSeesAsync(
        ISchoolDirectory school,
        Guid userId,
        string role,
        Guid teachingAssignmentId,
        CancellationToken cancellationToken)
    {
        if (role == "Admin")
        {
            return;
        }

        var own = await school.ListAssignmentsForUserAsync(userId, role, cancellationToken).ConfigureAwait(false);

        if (!own.Any(item => item.Id == teachingAssignmentId))
        {
            throw new ForbiddenException("This homework does not belong to you.");
        }
    }
}

public sealed record DownloadSubmissionFileQuery(Guid SubmissionId, Guid UserId, string Role)
    : IQuery<HomeworkFileDto>;

internal sealed class DownloadSubmissionFileHandler(
    IHomeworkRepository repository,
    ISchoolDirectory school,
    IFileStorage storage) : IQueryHandler<DownloadSubmissionFileQuery, HomeworkFileDto>
{
    public async Task<HomeworkFileDto> HandleAsync(
        DownloadSubmissionFileQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var submission = await repository.FindSubmissionAsync(query.SubmissionId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new DomainException("Submission not found.");

        if (submission.StorageKey is not { } key)
        {
            throw new DomainException("This submission has no attachment.");
        }

        if (submission.StudentUserId != query.UserId)
        {
            var assignment = await repository.FindAssignmentAsync(submission.AssignmentId, cancellationToken)
                .ConfigureAwait(false)
                ?? throw new DomainException("Homework assignment not found.");

            if (query.Role != "Admin")
            {
                await ListSubmissionsHandler
                    .EnsureTeachesAsync(school, query.UserId, assignment.TeachingAssignmentId, cancellationToken)
                    .ConfigureAwait(false);
            }
        }

        var content = await storage.OpenAsync(StorageBuckets.Submissions, key, cancellationToken)
            .ConfigureAwait(false);

        return new HomeworkFileDto(
            content,
            submission.FileName ?? "attachment",
            submission.ContentType ?? "application/octet-stream");
    }
}
