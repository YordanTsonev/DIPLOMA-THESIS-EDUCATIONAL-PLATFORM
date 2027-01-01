namespace EduPlatform.Modules.Homework.Contracts;

public sealed record AssignmentDto(
    Guid Id,
    Guid TeachingAssignmentId,
    string SubjectName,
    string SchoolClassName,
    string Title,
    string? Description,
    DateOnly DueOn,
    bool IsGraded,
    bool IsOverdue,
    int SubmissionCount,
    int ReviewedCount,
    int StudentCount,
    string? FileName,
    long? SizeBytes,
    Guid? ExamId,
    string? ExamTitle,
    int ExamQuestionCount,
    int ExamDurationMinutes);

public sealed record SubmissionDto(
    Guid Id,
    Guid AssignmentId,
    Guid StudentUserId,
    string StudentName,
    string Text,
    DateTimeOffset SubmittedAt,
    bool IsLate,
    string Origin,
    decimal? Mark,
    string? Feedback,
    DateTimeOffset? ReviewedAt,
    Guid? GradeId,
    string? FileName,
    long? SizeBytes);

public sealed record HomeworkRosterRowDto(
    Guid StudentUserId,
    string StudentName,
    SubmissionDto? Submission);

public sealed record StudentAssignmentDto(
    Guid Id,
    Guid TeachingAssignmentId,
    string SubjectName,
    string Title,
    string? Description,
    DateOnly DueOn,
    bool IsGraded,
    bool IsOverdue,
    SubmissionDto? Submission,
    string? FileName,
    long? SizeBytes,
    Guid? ExamId,
    string? ExamTitle,
    int ExamQuestionCount,
    int ExamDurationMinutes,
    bool ExamSubmitted,
    int? ExamScore,
    int ExamMaxScore,
    decimal? ExamMark,
    bool ExamReleased);

public interface IHomeworkDirectory
{
    Task<bool> ExamIsUsedAsync(Guid examId, CancellationToken cancellationToken = default);
}

public interface IHomeworkWriter
{
    Task MarkExamSolvedAsync(Guid examId, Guid studentUserId, CancellationToken cancellationToken = default);
}
