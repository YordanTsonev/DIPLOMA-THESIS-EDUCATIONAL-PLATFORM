namespace EduPlatform.Modules.SchoolStructure.Contracts;

public sealed record AcademicYearDto(
    Guid Id,
    string Name,
    DateOnly StartsOn,
    DateOnly EndsOn,
    bool IsCurrent,
    DateOnly? FirstTermEndsOn = null,
    DateOnly? SecondTermStartsOn = null);

public sealed record SubjectDto(Guid Id, string Name, string Code, bool IsActive);

public sealed record SchoolClassDto(
    Guid Id,
    Guid AcademicYearId,
    string AcademicYearName,
    int Grade,
    string Section,
    string DisplayName,
    Guid? HomeroomTeacherId,
    string? HomeroomTeacherName,
    int StudentCount);

public sealed record ClassStudentDto(
    Guid StudentUserId,
    string FullName,
    string Email,
    DateTimeOffset EnrolledAt);

public sealed record TeachingAssignmentDto(
    Guid Id,
    Guid TeacherUserId,
    string TeacherName,
    Guid SubjectId,
    string SubjectName,
    Guid SchoolClassId,
    string SchoolClassName,
    int WeeklyHours);

public sealed record ScheduleSlotDto(
    Guid Id,
    Guid TeachingAssignmentId,
    DayOfWeek DayOfWeek,
    int Period,
    TimeOnly StartsAt,
    TimeOnly EndsAt,
    string? Room,
    Guid SubjectId,
    string SubjectName,
    Guid SchoolClassId,
    string SchoolClassName,
    Guid TeacherUserId,
    string TeacherName);

public sealed record CalendarEventDto(
    Guid Id,
    string Type,
    string Title,
    string? Description,
    DateOnly StartsOn,
    DateOnly EndsOn,
    Guid? SchoolClassId,
    string? SchoolClassName,
    Guid? SubjectId,
    string? SubjectName,
    int? Period,
    bool IsSchoolWide);

public sealed record CalendarNoteDto(
    Guid Id,
    DateOnly Date,
    string Text,
    DateTimeOffset UpdatedAt);

public sealed record ChildDto(
    Guid StudentUserId,
    string FullName,
    string Email,
    Guid? SchoolClassId,
    string? SchoolClassName);

public interface ISchoolDirectory
{
    Task<IReadOnlyList<ChildDto>> ListChildrenAsync(
        Guid parentUserId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TeachingAssignmentDto>> ListAssignmentsForUserAsync(
        Guid userId,
        string role,
        CancellationToken cancellationToken = default);

    Task<TeachingAssignmentDto?> FindAssignmentAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SubjectDto>> ListSubjectsAsync(CancellationToken cancellationToken = default);

    Task<Guid?> FindClassOfStudentAsync(Guid studentUserId, CancellationToken cancellationToken = default);

    Task<Guid?> FindHomeroomTeacherOfClassAsync(
        Guid schoolClassId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SchoolClassDto>> ListHomeroomClassesOfTeacherAsync(
        Guid teacherUserId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TeachingAssignmentDto>> ListAssignmentsOfClassAsync(
        Guid schoolClassId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ClassStudentDto>> ListClassStudentsAsync(
        Guid schoolClassId,
        CancellationToken cancellationToken = default);

    Task<SchoolClassDto?> FindClassAsync(Guid schoolClassId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> ListStudentIdsOfGradeAsync(
        int grade,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> ListStudentIdsOfSchoolAsync(
        int fromGrade,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SchoolClassDto>> ListClassesAsync(
        Guid? academicYearId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> ListParentIdsOfStudentsAsync(
        IReadOnlyCollection<Guid> studentUserIds,
        CancellationToken cancellationToken = default);

    Task<AcademicYearDto?> FindCurrentAcademicYearAsync(CancellationToken cancellationToken = default);

    Task<int?> ResolveTermAsync(DateOnly day, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<int>> ListPeriodsOfAssignmentAsync(
        Guid teachingAssignmentId,
        DayOfWeek dayOfWeek,
        CancellationToken cancellationToken = default);
}
