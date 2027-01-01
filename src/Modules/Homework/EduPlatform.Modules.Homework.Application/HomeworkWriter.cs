using EduPlatform.Modules.Homework.Application.Abstractions;
using EduPlatform.Modules.Homework.Contracts;
using EduPlatform.Modules.Homework.Domain;

namespace EduPlatform.Modules.Homework.Application;

public sealed class HomeworkWriter(IHomeworkRepository repository) : IHomeworkWriter
{
    public async Task MarkExamSolvedAsync(
        Guid examId,
        Guid studentUserId,
        CancellationToken cancellationToken = default)
    {
        var assignment = await repository.FindAssignmentByExamAsync(examId, cancellationToken)
            .ConfigureAwait(false);

        if (assignment is null)
        {
            return;
        }

        var existing = await repository
            .FindSubmissionOfStudentAsync(assignment.Id, studentUserId, cancellationToken)
            .ConfigureAwait(false);

        if (existing is not null)
        {
            return;
        }

        repository.AddSubmission(
            Submission.ForExam(
                assignment.Id,
                studentUserId,
                assignment.DueOn,
                DateOnly.FromDateTime(DateTime.UtcNow)));

        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
