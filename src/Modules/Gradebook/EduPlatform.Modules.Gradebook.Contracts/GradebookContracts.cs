namespace EduPlatform.Modules.Gradebook.Contracts;

public sealed record GradeDto(
    Guid Id,
    Guid StudentUserId,
    string StudentName,
    Guid TeachingAssignmentId,
    string SubjectName,
    decimal Value,
    string Kind,
    string Reason,
    string? Comment,
    DateTimeOffset GivenAt,
    int? TermNumber = null);

public sealed record AbsenceDto(
    Guid Id,
    Guid StudentUserId,
    string StudentName,
    Guid TeachingAssignmentId,
    string SubjectName,
    DateOnly Date,
    int Period,
    string Kind,
    string? Note,
    string? ExcusedFor,
    DateTimeOffset? ExcusedAt);

public sealed record RemarkDto(
    Guid Id,
    Guid StudentUserId,
    string StudentName,
    Guid TeachingAssignmentId,
    string SubjectName,
    string Kind,
    string Text,
    Guid TeacherUserId,
    string TeacherName,
    DateTimeOffset GivenAt);

public sealed record SubjectRemarksDto(
    Guid TeachingAssignmentId,
    string SubjectName,
    string TeacherName,
    int Warnings,
    int Praises,
    IReadOnlyList<RemarkDto> Remarks);

public sealed record StudentRemarksDto(
    Guid StudentUserId,
    string StudentName,
    IReadOnlyList<SubjectRemarksDto> Subjects);

public sealed record TermPerformanceDto(
    int Number,
    IReadOnlyList<GradeDto> CurrentGrades,
    GradeDto? TermGrade,
    decimal? Average);

public sealed record SubjectPerformanceDto(
    Guid TeachingAssignmentId,
    string SubjectName,
    IReadOnlyList<GradeDto> Grades,
    decimal? Average,
    int UnexcusedAbsences,
    int ExcusedAbsences,
    int LateArrivals,
    IReadOnlyList<AbsenceDto> Absences,
    IReadOnlyList<TermPerformanceDto> Terms,
    GradeDto? AnnualGrade);

public sealed record StudentReportDto(
    Guid StudentUserId,
    string StudentName,
    IReadOnlyList<SubjectPerformanceDto> Subjects,
    decimal? OverallAverage);

public interface IGradebookWriter
{
    Task<GradeDto> GiveHomeworkGradeAsync(
        Guid studentUserId,
        Guid teachingAssignmentId,
        decimal value,
        Guid teacherUserId,
        string? comment,
        CancellationToken cancellationToken = default);

    Task<GradeDto> GiveTestGradeAsync(
        Guid studentUserId,
        Guid teachingAssignmentId,
        decimal value,
        Guid teacherUserId,
        string? comment,
        CancellationToken cancellationToken = default);

    Task RemoveGradeAsync(Guid gradeId, CancellationToken cancellationToken = default);
}

public sealed record StandingRankDto(string Label, int? Position, int Total);

public sealed record TrendPointDto(
    DateOnly Week,
    decimal? Student,
    decimal? ClassAverage,
    decimal? SchoolAverage);

public sealed record StudentStandingDto(
    decimal? Average,
    int GradeCount,
    StandingRankDto ClassRank,
    StandingRankDto GradeRank,
    StandingRankDto SchoolRank,
    IReadOnlyList<TrendPointDto> AverageTrend,
    IReadOnlyList<TrendPointDto> CountTrend);
