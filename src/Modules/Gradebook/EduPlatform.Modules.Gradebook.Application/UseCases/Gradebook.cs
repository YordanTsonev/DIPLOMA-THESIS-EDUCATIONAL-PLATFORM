using EduPlatform.BuildingBlocks.Application.Messaging;
using EduPlatform.BuildingBlocks.Domain;
using EduPlatform.Modules.Gradebook.Application.Abstractions;
using EduPlatform.Modules.Gradebook.Contracts;
using EduPlatform.Modules.Gradebook.Domain;
using EduPlatform.Modules.SchoolStructure.Contracts;
using FluentValidation;

namespace EduPlatform.Modules.Gradebook.Application.UseCases;

public sealed record GetClassGradebookQuery(Guid TeachingAssignmentId, Guid TeacherUserId, string Role)
    : IQuery<ClassGradebookDto>;

public sealed record ClassGradebookDto(
    Guid TeachingAssignmentId,
    string SubjectName,
    string SchoolClassName,
    IReadOnlyList<StudentRowDto> Students);

public sealed record StudentRowDto(
    Guid StudentUserId,
    string StudentName,
    IReadOnlyList<GradeDto> Grades,
    decimal? Average,
    int UnexcusedAbsences,
    int ExcusedAbsences,
    int LateArrivals,
    IReadOnlyList<AbsenceDto> Absences,
    IReadOnlyList<TermPerformanceDto> Terms,
    GradeDto? AnnualGrade);

internal sealed class GetClassGradebookHandler(
    IGradebookReadStore store,
    ISchoolDirectory school) : IQueryHandler<GetClassGradebookQuery, ClassGradebookDto>
{
    public async Task<ClassGradebookDto> HandleAsync(
        GetClassGradebookQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var assignment = await school.FindAssignmentAsync(query.TeachingAssignmentId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new DomainException("Teaching assignment not found.");

        if (query.Role == "Teacher" && assignment.TeacherUserId != query.TeacherUserId)
        {
            throw new ForbiddenException("You do not teach this subject to this class.");
        }

        var students = await school
            .ListClassStudentsAsync(assignment.SchoolClassId, cancellationToken)
            .ConfigureAwait(false);

        var grades = await store
            .ListGradesAsync(query.TeachingAssignmentId, cancellationToken)
            .ConfigureAwait(false);

        var absences = await store
            .ListAbsencesAsync(query.TeachingAssignmentId, cancellationToken)
            .ConfigureAwait(false);

        var year = await school.FindCurrentAcademicYearAsync(cancellationToken).ConfigureAwait(false);

        var rows = students.Select(student =>
        {
            var own = grades.Where(grade => grade.StudentUserId == student.StudentUserId).ToList();
            var missed = absences.Where(absence => absence.StudentUserId == student.StudentUserId).ToList();

            return new StudentRowDto(
                student.StudentUserId,
                student.FullName,
                own,
                Average(own),
                missed.Count(item => item.Kind == nameof(AbsenceKind.Unexcused)),
                missed.Count(item => item.Kind == nameof(AbsenceKind.Excused)),
                missed.Count(item => item.Kind == nameof(AbsenceKind.Late)),
                [.. missed.OrderByDescending(item => item.Date).ThenBy(item => item.Period)],
                GetStudentReportHandler.BuildTerms(own, year),
                own.LastOrDefault(grade => grade.Kind == nameof(GradeKind.Annual)));
        }).ToList();

        return new ClassGradebookDto(
            assignment.Id, assignment.SubjectName, assignment.SchoolClassName, rows);
    }

    internal static decimal? Average(IReadOnlyCollection<GradeDto> grades)
    {
        var current = grades
            .Where(grade => grade.Kind == nameof(GradeKind.Current))
            .Select(grade => grade.Value)
            .ToList();

        return current.Count == 0
            ? null
            : Math.Round(current.Average(), 2, MidpointRounding.AwayFromZero);
    }
}

public sealed record GetStudentReportQuery(Guid StudentUserId, Guid CallerUserId, string CallerRole)
    : IQuery<StudentReportDto>;

internal sealed class GetStudentReportHandler(
    IGradebookReadStore store,
    ISchoolDirectory school) : IQueryHandler<GetStudentReportQuery, StudentReportDto>
{
    public async Task<StudentReportDto> HandleAsync(
        GetStudentReportQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        await EnsureMaySeeAsync(school, query, cancellationToken).ConfigureAwait(false);

        var assignments = await school
            .ListAssignmentsForUserAsync(query.StudentUserId, "Student", cancellationToken)
            .ConfigureAwait(false);

        var grades = await store
            .ListGradesForStudentAsync(query.StudentUserId, cancellationToken)
            .ConfigureAwait(false);

        var absences = await store
            .ListAbsencesForStudentAsync(query.StudentUserId, cancellationToken)
            .ConfigureAwait(false);

        var year = await school.FindCurrentAcademicYearAsync(cancellationToken).ConfigureAwait(false);

        var subjects = assignments.Select(assignment =>
        {
            var own = grades.Where(grade => grade.TeachingAssignmentId == assignment.Id).ToList();
            var missed = absences.Where(item => item.TeachingAssignmentId == assignment.Id).ToList();

            return new SubjectPerformanceDto(
                assignment.Id,
                assignment.SubjectName,
                own,
                GetClassGradebookHandler.Average(own),
                missed.Count(item => item.Kind == nameof(AbsenceKind.Unexcused)),
                missed.Count(item => item.Kind == nameof(AbsenceKind.Excused)),
                missed.Count(item => item.Kind == nameof(AbsenceKind.Late)),
                [.. missed.OrderByDescending(item => item.Date).ThenBy(item => item.Period)],
                BuildTerms(own, year),
                own.LastOrDefault(grade => grade.Kind == nameof(GradeKind.Annual)));
        }).ToList();

        var withGrades = subjects.Where(subject => subject.Average is not null).ToList();

        var overall = withGrades.Count == 0
            ? (decimal?)null
            : Math.Round(withGrades.Average(subject => subject.Average!.Value), 2, MidpointRounding.AwayFromZero);

        var name = grades.Select(grade => grade.StudentName).FirstOrDefault() ?? string.Empty;

        return new StudentReportDto(query.StudentUserId, name, subjects, overall);
    }

    internal static IReadOnlyList<TermPerformanceDto> BuildTerms(
        IReadOnlyList<GradeDto> grades,
        AcademicYearDto? year)
    {
        var terms = new List<TermPerformanceDto>(2);

        for (var number = 1; number <= 2; number++)
        {
            var inTerm = grades.Where(grade => TermOf(grade, year) == number).ToList();
            var current = inTerm.Where(grade => grade.Kind == nameof(GradeKind.Current)).ToList();

            terms.Add(new TermPerformanceDto(
                number,
                current,
                inTerm.LastOrDefault(grade => grade.Kind == nameof(GradeKind.Term)),
                GetClassGradebookHandler.Average(current)));
        }

        return terms;
    }

    internal static int? TermOf(GradeDto grade, AcademicYearDto? year)
    {
        if (grade.TermNumber is { } stored)
        {
            return stored;
        }

        if (year is null || year.FirstTermEndsOn is not { } firstEnds || year.SecondTermStartsOn is not { } secondStarts)
        {
            return null;
        }

        var day = DateOnly.FromDateTime(grade.GivenAt.UtcDateTime);

        if (day < year.StartsOn || day > year.EndsOn)
        {
            return null;
        }

        if (day <= firstEnds)
        {
            return 1;
        }

        return day >= secondStarts ? 2 : null;
    }

    private static async Task EnsureMaySeeAsync(
        ISchoolDirectory school,
        GetStudentReportQuery query,
        CancellationToken cancellationToken)
    {
        if (query.CallerUserId == query.StudentUserId)
        {
            return;
        }

        if (query.CallerRole is "Admin" or "Teacher")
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

public sealed record GiveGradeCommand(
    Guid StudentUserId,
    Guid TeachingAssignmentId,
    decimal Value,
    GradeKind Kind,
    GradeReason Reason,
    string? Comment,
    Guid TeacherUserId) : ICommand<GradeDto>;

internal sealed class GiveGradeValidator : AbstractValidator<GiveGradeCommand>
{
    public GiveGradeValidator()
    {
        RuleFor(command => command.StudentUserId).NotEmpty();
        RuleFor(command => command.TeachingAssignmentId).NotEmpty();
        RuleFor(command => command.Value).InclusiveBetween(Grade.MinValue, Grade.MaxValue);
        RuleFor(command => command.Kind).IsInEnum();
        RuleFor(command => command.Reason).IsInEnum();
        RuleFor(command => command.Comment).MaximumLength(Grade.MaxCommentLength);
    }
}

internal sealed class GiveGradeHandler(
    IGradebookRepository repository,
    IGradebookReadStore store,
    ISchoolDirectory school) : ICommandHandler<GiveGradeCommand, GradeDto>
{
    public async Task<GradeDto> HandleAsync(GiveGradeCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        await EnsureTeachesAsync(school, command.TeacherUserId, command.TeachingAssignmentId, cancellationToken)
            .ConfigureAwait(false);

        await EnsureEnrolledAsync(school, command.TeachingAssignmentId, command.StudentUserId, cancellationToken)
            .ConfigureAwait(false);

        var term = await school
            .ResolveTermAsync(DateOnly.FromDateTime(DateTime.UtcNow), cancellationToken)
            .ConfigureAwait(false);

        var grade = Grade.Give(
            command.StudentUserId,
            command.TeachingAssignmentId,
            command.Value,
            command.Kind,
            command.Reason,
            command.TeacherUserId,
            command.Comment,
            command.Kind == GradeKind.Annual ? null : term);

        repository.AddGrade(grade);

        var lesson = await school.FindAssignmentAsync(command.TeachingAssignmentId, cancellationToken)
            .ConfigureAwait(false);

        repository.EnqueueNotification(
            command.StudentUserId,
            "Grade",
            $"Нова оценка по {lesson?.SubjectName}",
            $"{grade.Value:0.##} · {ReasonLabel(command.Reason.ToString())}",
            "/student/grades");

        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return await store.FindGradeAsync(grade.Id, cancellationToken).ConfigureAwait(false)
            ?? throw new DomainException("The grade could not be read back.");
    }

    internal static string AbsenceLabel(string kind) => kind switch
    {
        nameof(AbsenceKind.Unexcused) => "Неизвинено отсъствие",
        nameof(AbsenceKind.Excused) => "Извинено отсъствие",
        nameof(AbsenceKind.Late) => "Закъснение",
        _ => "Отсъствие",
    };

    internal static string ReasonLabel(string reason) => reason switch
    {
        nameof(GradeReason.Oral) => "Устно изпитване",
        nameof(GradeReason.Written) => "Писмена работа",
        nameof(GradeReason.Test) => "Тест",
        nameof(GradeReason.Homework) => "Домашна работа",
        nameof(GradeReason.Project) => "Проект",
        nameof(GradeReason.Activity) => "Активност",
        _ => reason,
    };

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
            throw new DomainException("You do not teach this subject to this class.");
        }
    }

    internal static async Task EnsureEnrolledAsync(
        ISchoolDirectory school,
        Guid teachingAssignmentId,
        Guid studentUserId,
        CancellationToken cancellationToken)
    {
        var assignment = await school.FindAssignmentAsync(teachingAssignmentId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new DomainException("Teaching assignment not found.");

        var students = await school
            .ListClassStudentsAsync(assignment.SchoolClassId, cancellationToken)
            .ConfigureAwait(false);

        if (!students.Any(student => student.StudentUserId == studentUserId))
        {
            throw new DomainException("This student is not enrolled in the class.");
        }
    }
}

public sealed record DeleteGradeCommand(Guid GradeId, Guid TeacherUserId) : ICommand;

internal sealed class DeleteGradeHandler(
    IGradebookRepository repository,
    ISchoolDirectory school) : CommandHandler<DeleteGradeCommand>
{
    protected override async Task HandleCoreAsync(DeleteGradeCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var grade = await repository.FindGradeAsync(command.GradeId, cancellationToken).ConfigureAwait(false)
            ?? throw new DomainException("Grade not found.");

        await GiveGradeHandler
            .EnsureTeachesAsync(school, command.TeacherUserId, grade.TeachingAssignmentId, cancellationToken)
            .ConfigureAwait(false);

        repository.RemoveGrade(grade);
        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}

public sealed record RecordAbsenceCommand(
    Guid StudentUserId,
    Guid TeachingAssignmentId,
    DateOnly Date,
    int Period,
    AbsenceKind Kind,
    string? Note,
    Guid TeacherUserId) : ICommand<AbsenceDto>;

internal sealed class RecordAbsenceValidator : AbstractValidator<RecordAbsenceCommand>
{
    public RecordAbsenceValidator()
    {
        RuleFor(command => command.StudentUserId).NotEmpty();
        RuleFor(command => command.TeachingAssignmentId).NotEmpty();
        RuleFor(command => command.Period).InclusiveBetween(1, 10);
        RuleFor(command => command.Kind).IsInEnum();
        RuleFor(command => command.Note).MaximumLength(Absence.MaxNoteLength);
    }
}

internal sealed class RecordAbsenceHandler(
    IGradebookRepository repository,
    IGradebookReadStore store,
    ISchoolDirectory school) : ICommandHandler<RecordAbsenceCommand, AbsenceDto>
{
    public async Task<AbsenceDto> HandleAsync(RecordAbsenceCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        await GiveGradeHandler
            .EnsureTeachesAsync(school, command.TeacherUserId, command.TeachingAssignmentId, cancellationToken)
            .ConfigureAwait(false);

        await GiveGradeHandler
            .EnsureEnrolledAsync(school, command.TeachingAssignmentId, command.StudentUserId, cancellationToken)
            .ConfigureAwait(false);

        var periods = await school
            .ListPeriodsOfAssignmentAsync(command.TeachingAssignmentId, command.Date.DayOfWeek, cancellationToken)
            .ConfigureAwait(false);

        if (periods.Count == 0)
        {
            throw new DomainException("You have no lesson in this subject on that day.");
        }

        if (!periods.Contains(command.Period))
        {
            throw new DomainException(
                $"On that day your lesson is period {string.Join(", ", periods)}, not {command.Period}.");
        }

        if (await repository.AbsenceExistsAsync(
                command.StudentUserId, command.TeachingAssignmentId, command.Date, command.Period, cancellationToken)
            .ConfigureAwait(false))
        {
            throw new DomainException("This absence is already recorded.");
        }

        var absence = Absence.Record(
            command.StudentUserId,
            command.TeachingAssignmentId,
            command.Date,
            command.Period,
            command.Kind,
            command.TeacherUserId,
            command.Note);

        repository.AddAbsence(absence);

        var lesson = await school.FindAssignmentAsync(command.TeachingAssignmentId, cancellationToken)
            .ConfigureAwait(false);

        repository.EnqueueNotification(
            command.StudentUserId,
            "Absence",
            $"{GiveGradeHandler.AbsenceLabel(command.Kind.ToString())} по {lesson?.SubjectName}",
            $"{command.Date:dd.MM} · {command.Period} час",
            "/student/grades");

        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return await store.FindAbsenceAsync(absence.Id, cancellationToken).ConfigureAwait(false)
            ?? throw new DomainException("The absence could not be read back.");
    }
}

public sealed record ListHomeroomClassesQuery(Guid TeacherUserId) : IQuery<IReadOnlyList<SchoolClassDto>>;

internal sealed class ListHomeroomClassesHandler(ISchoolDirectory school)
    : IQueryHandler<ListHomeroomClassesQuery, IReadOnlyList<SchoolClassDto>>
{
    public Task<IReadOnlyList<SchoolClassDto>> HandleAsync(
        ListHomeroomClassesQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        return school.ListHomeroomClassesOfTeacherAsync(query.TeacherUserId, cancellationToken);
    }
}

public sealed record ListHomeroomAbsencesQuery(Guid TeacherUserId, Guid? SchoolClassId)
    : IQuery<IReadOnlyList<AbsenceDto>>;

internal sealed class ListHomeroomAbsencesHandler(
    IGradebookReadStore store,
    ISchoolDirectory school) : IQueryHandler<ListHomeroomAbsencesQuery, IReadOnlyList<AbsenceDto>>
{
    public async Task<IReadOnlyList<AbsenceDto>> HandleAsync(
        ListHomeroomAbsencesQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var classes = await school
            .ListHomeroomClassesOfTeacherAsync(query.TeacherUserId, cancellationToken)
            .ConfigureAwait(false);

        if (classes.Count == 0)
        {
            return [];
        }

        var chosen = query.SchoolClassId is { } requested
            ? classes.SingleOrDefault(schoolClass => schoolClass.Id == requested)
                ?? throw new ForbiddenException("You are not the homeroom teacher of this class.")
            : classes[0];

        var assignments = await school
            .ListAssignmentsOfClassAsync(chosen.Id, cancellationToken)
            .ConfigureAwait(false);

        return assignments.Count == 0
            ? []
            : await store
                .ListAbsencesForAssignmentsAsync(
                    [.. assignments.Select(assignment => assignment.Id)], cancellationToken)
                .ConfigureAwait(false);
    }
}

public sealed record ExcuseAbsenceCommand(
    Guid AbsenceId,
    ExcuseReason Reason,
    string? Note,
    Guid UserId,
    string Role) : ICommand<AbsenceDto>;

internal sealed class ExcuseAbsenceValidator : AbstractValidator<ExcuseAbsenceCommand>
{
    public ExcuseAbsenceValidator()
    {
        RuleFor(command => command.AbsenceId).NotEmpty();
        RuleFor(command => command.Reason).IsInEnum();
        RuleFor(command => command.Note).MaximumLength(Absence.MaxNoteLength);
    }
}

internal sealed class ExcuseAbsenceHandler(
    IGradebookRepository repository,
    IGradebookReadStore store,
    ISchoolDirectory school) : ICommandHandler<ExcuseAbsenceCommand, AbsenceDto>
{
    public async Task<AbsenceDto> HandleAsync(ExcuseAbsenceCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var absence = await repository.FindAbsenceAsync(command.AbsenceId, cancellationToken).ConfigureAwait(false)
            ?? throw new DomainException("Absence not found.");

        if (!string.Equals(command.Role, "Admin", StringComparison.Ordinal))
        {
            var lesson = await school
                .FindAssignmentAsync(absence.TeachingAssignmentId, cancellationToken)
                .ConfigureAwait(false)
                ?? throw new DomainException("Teaching assignment not found.");

            var homeroomTeacherId = await school
                .FindHomeroomTeacherOfClassAsync(lesson.SchoolClassId, cancellationToken)
                .ConfigureAwait(false);

            if (homeroomTeacherId != command.UserId)
            {
                throw new ForbiddenException(
                    "Only the homeroom teacher of the class this absence belongs to can excuse it.");
            }
        }

        var wasExcused = absence.Kind == AbsenceKind.Excused;

        absence.Excuse(command.Reason, command.Note);

        if (!wasExcused)
        {
            var subject = await school
                .FindAssignmentAsync(absence.TeachingAssignmentId, cancellationToken)
                .ConfigureAwait(false);

            var when = $"{absence.Date:dd.MM} · {absence.Period} час";

            repository.EnqueueNotification(
                absence.StudentUserId,
                "Absence",
                $"Извинено отсъствие по {subject?.SubjectName}",
                $"{when} · {ExcuseLabel(command.Reason)}",
                "/student/grades");
        }

        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return await store.FindAbsenceAsync(absence.Id, cancellationToken).ConfigureAwait(false)
            ?? throw new DomainException("The absence could not be read back.");
    }

    internal static string ExcuseLabel(ExcuseReason reason) => reason switch
    {
        ExcuseReason.Medical => "медицински причини",
        ExcuseReason.Family => "семейни причини",
        _ => "други причини",
    };
}
