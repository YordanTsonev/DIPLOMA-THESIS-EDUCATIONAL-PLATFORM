using EduPlatform.BuildingBlocks.Application.Messaging;
using EduPlatform.Modules.Assessment.Application.UseCases;
using EduPlatform.Modules.Homework.Application.UseCases;
using EduPlatform.Modules.SchoolStructure.Contracts;

namespace EduPlatform.Api.Endpoints;

internal static class StudentDeadlines
{
    public static async Task<IReadOnlyList<CalendarEventDto>> ForStudentAsync(
        IDispatcher dispatcher,
        Guid studentUserId,
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken)
    {
        var homework = await dispatcher
            .QueryAsync(new ListMyHomeworkQuery(studentUserId), cancellationToken)
            .ConfigureAwait(false);

        var exams = await dispatcher
            .QueryAsync(new ListMyExamsQuery(studentUserId), cancellationToken)
            .ConfigureAwait(false);

        var due = homework
            .Where(item => item.Submission is null && !item.ExamSubmitted)
            .Where(item => item.DueOn >= from && item.DueOn <= to)
            .Select(item => new CalendarEventDto(
                item.Id,
                "Deadline",
                item.Title,
                $"Краен срок за домашно по {item.SubjectName}",
                item.DueOn,
                item.DueOn,
                null,
                null,
                null,
                item.SubjectName,
                null,
                false));

        var sittings = exams
            .Where(item => !item.IsSubmitted && item.ClosesAt is not null)
            .Select(item => (Exam: item, On: DateOnly.FromDateTime(item.ClosesAt!.Value.LocalDateTime)))
            .Where(item => item.On >= from && item.On <= to)
            .Select(item => new CalendarEventDto(
                item.Exam.ExamId,
                "Test",
                item.Exam.Title,
                $"Краен срок за теста по {item.Exam.SubjectName}",
                item.On,
                item.On,
                null,
                null,
                null,
                item.Exam.SubjectName,
                null,
                false));

        return [.. due, .. sittings];
    }
}
