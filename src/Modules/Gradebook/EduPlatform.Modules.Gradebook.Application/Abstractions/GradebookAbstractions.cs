using EduPlatform.Modules.Gradebook.Contracts;
using EduPlatform.Modules.Gradebook.Domain;

namespace EduPlatform.Modules.Gradebook.Application.Abstractions;

public interface IGradebookRepository
{
    Task<Grade?> FindGradeAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Absence?> FindAbsenceAsync(Guid id, CancellationToken cancellationToken = default);

    Task<bool> AbsenceExistsAsync(
        Guid studentUserId,
        Guid teachingAssignmentId,
        DateOnly lessonDate,
        int period,
        CancellationToken cancellationToken = default);

    void AddGrade(Grade grade);

    void RemoveGrade(Grade grade);

    void AddAbsence(Absence absence);

    Task<Remark?> FindRemarkAsync(Guid id, CancellationToken cancellationToken = default);

    void AddRemark(Remark remark);

    void RemoveRemark(Remark remark);

    void EnqueueNotification(Guid recipientUserId, string kind, string title, string? body, string? link);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}

public sealed record GradePointDto(
    Guid StudentUserId,
    Guid TeachingAssignmentId,
    decimal Value,
    DateTimeOffset GivenAt);

public interface IGradebookReadStore
{
    Task<IReadOnlyList<GradePointDto>> ListCurrentGradePointsAsync(
        IReadOnlyCollection<Guid> studentUserIds,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<GradeDto>> ListGradesAsync(
        Guid teachingAssignmentId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<GradeDto>> ListGradesForStudentAsync(
        Guid studentUserId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AbsenceDto>> ListAbsencesAsync(
        Guid teachingAssignmentId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AbsenceDto>> ListAbsencesForAssignmentsAsync(
        IReadOnlyCollection<Guid> teachingAssignmentIds,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AbsenceDto>> ListAbsencesForStudentAsync(
        Guid studentUserId,
        CancellationToken cancellationToken = default);

    Task<GradeDto?> FindGradeAsync(Guid id, CancellationToken cancellationToken = default);

    Task<AbsenceDto?> FindAbsenceAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RemarkDto>> ListRemarksForStudentAsync(
        Guid studentUserId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RemarkDto>> ListRemarksAsync(
        Guid teachingAssignmentId,
        CancellationToken cancellationToken = default);
}
