using EduPlatform.BuildingBlocks.Application.Messaging;
using EduPlatform.BuildingBlocks.Domain;
using EduPlatform.Modules.Assessment.Application.Abstractions;
using EduPlatform.Modules.Assessment.Contracts;
using EduPlatform.Modules.Assessment.Domain;
using EduPlatform.Modules.Gradebook.Contracts;
using EduPlatform.Modules.Homework.Contracts;
using EduPlatform.Modules.Notifications.Contracts;
using EduPlatform.Modules.SchoolStructure.Contracts;
using FluentValidation;

namespace EduPlatform.Modules.Assessment.Application.UseCases;

public sealed record AnswerInput(Guid QuestionId, string? Text, IReadOnlyList<Guid> SelectedOptionIds);

public sealed record ListMyExamsQuery(Guid StudentUserId) : IQuery<IReadOnlyList<StudentExamDto>>;

internal sealed class ListMyExamsHandler(
    IAssessmentReadStore store,
    ISchoolDirectory school) : IQueryHandler<ListMyExamsQuery, IReadOnlyList<StudentExamDto>>
{
    public async Task<IReadOnlyList<StudentExamDto>> HandleAsync(
        ListMyExamsQuery query,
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

public sealed record StartAttemptCommand(Guid ExamId, Guid StudentUserId) : ICommand<AttemptSheetDto>;

internal sealed class StartAttemptHandler(
    IAssessmentRepository repository,
    ISchoolDirectory school) : ICommandHandler<StartAttemptCommand, AttemptSheetDto>
{
    public async Task<AttemptSheetDto> HandleAsync(StartAttemptCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var exam = await repository.FindExamAsync(command.ExamId, cancellationToken).ConfigureAwait(false)
            ?? throw new DomainException("Test not found.");

        await AttemptSheet
            .EnsureEnrolledAsync(school, command.StudentUserId, exam.TeachingAssignmentId, cancellationToken)
            .ConfigureAwait(false);

        var existing = await repository
            .FindAttemptOfStudentAsync(command.ExamId, command.StudentUserId, cancellationToken)
            .ConfigureAwait(false);

        var attempt = existing;

        if (attempt is null)
        {
            attempt = Attempt.Start(exam, command.StudentUserId, DateTimeOffset.UtcNow);
            repository.AddAttempt(attempt);
            await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        else if (attempt.Deadline <= DateTimeOffset.UtcNow
            && await AttemptSheet.FinalizeAsync(repository, exam, attempt, cancellationToken).ConfigureAwait(false))
        {
            await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        var questions = await repository
            .ListQuestionsAsync([.. exam.Items.Select(item => item.QuestionId)], cancellationToken)
            .ConfigureAwait(false);

        return AttemptSheet.Build(exam, attempt, questions, await SubjectNameAsync(school, exam, cancellationToken)
            .ConfigureAwait(false));
    }

    private static async Task<string> SubjectNameAsync(
        ISchoolDirectory school,
        Exam exam,
        CancellationToken cancellationToken)
    {
        var assignment = await school.FindAssignmentAsync(exam.TeachingAssignmentId, cancellationToken)
            .ConfigureAwait(false);

        return assignment?.SubjectName ?? string.Empty;
    }
}

public sealed record SaveAnswersCommand(Guid AttemptId, Guid StudentUserId, IReadOnlyList<AnswerInput> Answers)
    : ICommand<AttemptSheetDto>;

internal sealed class SaveAnswersHandler(
    IAssessmentRepository repository,
    ISchoolDirectory school) : ICommandHandler<SaveAnswersCommand, AttemptSheetDto>
{
    public async Task<AttemptSheetDto> HandleAsync(SaveAnswersCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var (exam, attempt) = await AttemptSheet
            .LoadOwnAsync(repository, command.AttemptId, command.StudentUserId, cancellationToken)
            .ConfigureAwait(false);

        var now = DateTimeOffset.UtcNow;

        foreach (var answer in command.Answers)
        {
            attempt.Answer(answer.QuestionId, answer.Text, answer.SelectedOptionIds, now);
        }

        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var questions = await repository
            .ListQuestionsAsync([.. exam.Items.Select(item => item.QuestionId)], cancellationToken)
            .ConfigureAwait(false);

        var assignment = await school.FindAssignmentAsync(exam.TeachingAssignmentId, cancellationToken)
            .ConfigureAwait(false);

        return AttemptSheet.Build(exam, attempt, questions, assignment?.SubjectName ?? string.Empty);
    }
}

public sealed record SubmitAttemptCommand(Guid AttemptId, Guid StudentUserId) : ICommand<AttemptSheetDto>;

internal sealed class SubmitAttemptHandler(
    IAssessmentRepository repository,
    ISchoolDirectory school,
    IHomeworkWriter homework) : ICommandHandler<SubmitAttemptCommand, AttemptSheetDto>
{
    public async Task<AttemptSheetDto> HandleAsync(SubmitAttemptCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var (exam, attempt) = await AttemptSheet
            .LoadOwnAsync(repository, command.AttemptId, command.StudentUserId, cancellationToken)
            .ConfigureAwait(false);

        var questions = await repository
            .ListQuestionsAsync([.. exam.Items.Select(item => item.QuestionId)], cancellationToken)
            .ConfigureAwait(false);

        attempt.Submit(AttemptSheet.Outcome(exam, attempt, questions), DateTimeOffset.UtcNow);
        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        await homework
            .MarkExamSolvedAsync(exam.Id, command.StudentUserId, cancellationToken)
            .ConfigureAwait(false);

        var assignment = await school.FindAssignmentAsync(exam.TeachingAssignmentId, cancellationToken)
            .ConfigureAwait(false);

        return AttemptSheet.Build(exam, attempt, questions, assignment?.SubjectName ?? string.Empty);
    }
}

public sealed record ListAttemptsQuery(Guid ExamId, Guid TeacherUserId)
    : IQuery<IReadOnlyList<ExamRosterRowDto>>;

internal sealed class ListAttemptsHandler(
    IAssessmentRepository repository,
    IAssessmentReadStore store,
    ISchoolDirectory school) : IQueryHandler<ListAttemptsQuery, IReadOnlyList<ExamRosterRowDto>>
{
    public async Task<IReadOnlyList<ExamRosterRowDto>> HandleAsync(
        ListAttemptsQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var exam = await repository.FindExamAsync(query.ExamId, cancellationToken).ConfigureAwait(false)
            ?? throw new DomainException("Test not found.");

        await ListExamsHandler
            .EnsureTeachesAsync(school, query.TeacherUserId, exam.TeachingAssignmentId, cancellationToken)
            .ConfigureAwait(false);

        var attempts = await store.ListAttemptsAsync(query.ExamId, cancellationToken).ConfigureAwait(false);

        var teaching = await school
            .FindAssignmentAsync(exam.TeachingAssignmentId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new DomainException("Teaching assignment not found.");

        var students = await school
            .ListClassStudentsAsync(teaching.SchoolClassId, cancellationToken)
            .ConfigureAwait(false);

        var sat = attempts
            .GroupBy(item => item.StudentUserId)
            .ToDictionary(group => group.Key, group => group.First());

        return students
            .Select(student => new ExamRosterRowDto(
                student.StudentUserId,
                student.FullName,
                sat.GetValueOrDefault(student.StudentUserId)))
            .OrderBy(row => row.StudentName, StringComparer.CurrentCulture)
            .ToList();
    }
}

public sealed record ReviewAnswerCommand(
    Guid AttemptId,
    Guid QuestionId,
    int Points,
    string? Feedback,
    Guid TeacherUserId) : ICommand<AttemptDto>;

internal sealed class ReviewAnswerHandler(
    IAssessmentRepository repository,
    IAssessmentReadStore store,
    ISchoolDirectory school) : ICommandHandler<ReviewAnswerCommand, AttemptDto>
{
    public async Task<AttemptDto> HandleAsync(ReviewAnswerCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var attempt = await repository.FindAttemptAsync(command.AttemptId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new DomainException("Attempt not found.");

        var exam = await repository.FindExamAsync(attempt.ExamId, cancellationToken).ConfigureAwait(false)
            ?? throw new DomainException("Test not found.");

        await ListExamsHandler
            .EnsureTeachesAsync(school, command.TeacherUserId, exam.TeachingAssignmentId, cancellationToken)
            .ConfigureAwait(false);

        var item = exam.Items.SingleOrDefault(entry => entry.QuestionId == command.QuestionId)
            ?? throw new DomainException("This question is not part of the test.");

        if (command.Points > item.Points)
        {
            throw new DomainException($"This question is worth at most {item.Points} points.");
        }

        attempt.Review(command.QuestionId, command.Points, command.Feedback);
        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return await store.FindAttemptAsync(attempt.Id, cancellationToken).ConfigureAwait(false)
            ?? throw new DomainException("The attempt could not be read back.");
    }
}

public sealed record CommentAttemptCommand(Guid AttemptId, string? Feedback, Guid TeacherUserId)
    : ICommand<AttemptDto>;

internal sealed class CommentAttemptValidator : AbstractValidator<CommentAttemptCommand>
{
    public CommentAttemptValidator()
    {
        RuleFor(command => command.AttemptId).NotEmpty();
        RuleFor(command => command.Feedback).MaximumLength(Attempt.MaxFeedbackLength);
    }
}

internal sealed class CommentAttemptHandler(
    IAssessmentRepository repository,
    IAssessmentReadStore store,
    ISchoolDirectory school,
    INotificationWriter notifications) : ICommandHandler<CommentAttemptCommand, AttemptDto>
{
    public async Task<AttemptDto> HandleAsync(CommentAttemptCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var attempt = await repository.FindAttemptAsync(command.AttemptId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new DomainException("Attempt not found.");

        var exam = await repository.FindExamAsync(attempt.ExamId, cancellationToken).ConfigureAwait(false)
            ?? throw new DomainException("Test not found.");

        await ListExamsHandler
            .EnsureTeachesAsync(school, command.TeacherUserId, exam.TeachingAssignmentId, cancellationToken)
            .ConfigureAwait(false);

        attempt.Comment(command.Feedback);
        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        if (attempt.Feedback is { } note)
        {
            await notifications.SendAsync(
                    attempt.StudentUserId,
                    "Exam",
                    $"Коментар по теста „{exam.Title}“",
                    note.Length <= 80 ? note : string.Concat(note.AsSpan(0, 79), "…"),
                    "/student/exams",
                    cancellationToken)
                .ConfigureAwait(false);
        }

        return await store.FindAttemptAsync(attempt.Id, cancellationToken).ConfigureAwait(false)
            ?? throw new DomainException("The attempt could not be read back.");
    }
}

public sealed record ReleaseAttemptCommand(Guid AttemptId, decimal? Mark, Guid TeacherUserId) : ICommand<AttemptDto>;

internal sealed class ReleaseAttemptHandler(
    IAssessmentRepository repository,
    IAssessmentReadStore store,
    ISchoolDirectory school,
    IGradebookWriter gradebook) : ICommandHandler<ReleaseAttemptCommand, AttemptDto>
{
    public async Task<AttemptDto> HandleAsync(ReleaseAttemptCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var attempt = await repository.FindAttemptAsync(command.AttemptId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new DomainException("Attempt not found.");

        var exam = await repository.FindExamAsync(attempt.ExamId, cancellationToken).ConfigureAwait(false)
            ?? throw new DomainException("Test not found.");

        await ListExamsHandler
            .EnsureTeachesAsync(school, command.TeacherUserId, exam.TeachingAssignmentId, cancellationToken)
            .ConfigureAwait(false);

        attempt.Release(command.Mark ?? attempt.SuggestedMark());

        var superseded = attempt.GradeId;

        var grade = await gradebook.GiveTestGradeAsync(
                attempt.StudentUserId,
                exam.TeachingAssignmentId,
                attempt.Mark!.Value,
                command.TeacherUserId,
                exam.Title,
                cancellationToken)
            .ConfigureAwait(false);

        attempt.AttachGrade(grade.Id);
        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        if (superseded is { } old)
        {
            await gradebook.RemoveGradeAsync(old, cancellationToken).ConfigureAwait(false);
        }

        return await store.FindAttemptAsync(attempt.Id, cancellationToken).ConfigureAwait(false)
            ?? throw new DomainException("The attempt could not be read back.");
    }
}

public sealed record GradeAbsenteeCommand(
    Guid ExamId,
    Guid StudentUserId,
    decimal Mark,
    Guid TeacherUserId) : ICommand<AttemptDto>;

internal sealed class GradeAbsenteeHandler(
    IAssessmentRepository repository,
    IAssessmentReadStore store,
    ISchoolDirectory school,
    IGradebookWriter gradebook) : ICommandHandler<GradeAbsenteeCommand, AttemptDto>
{
    public async Task<AttemptDto> HandleAsync(GradeAbsenteeCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var exam = await repository.FindExamAsync(command.ExamId, cancellationToken).ConfigureAwait(false)
            ?? throw new DomainException("Test not found.");

        await ListExamsHandler
            .EnsureTeachesAsync(school, command.TeacherUserId, exam.TeachingAssignmentId, cancellationToken)
            .ConfigureAwait(false);

        var attempt = await repository
            .FindAttemptOfStudentAsync(command.ExamId, command.StudentUserId, cancellationToken)
            .ConfigureAwait(false);

        if (attempt is null)
        {
            attempt = Attempt.Missing(exam, command.StudentUserId);
            repository.AddAttempt(attempt);
        }

        attempt.Release(command.Mark);

        var superseded = attempt.GradeId;

        var grade = await gradebook.GiveTestGradeAsync(
                attempt.StudentUserId,
                exam.TeachingAssignmentId,
                attempt.Mark!.Value,
                command.TeacherUserId,
                exam.Title,
                cancellationToken)
            .ConfigureAwait(false);

        attempt.AttachGrade(grade.Id);
        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        if (superseded is { } old)
        {
            await gradebook.RemoveGradeAsync(old, cancellationToken).ConfigureAwait(false);
        }

        return await store.FindAttemptAsync(attempt.Id, cancellationToken).ConfigureAwait(false)
            ?? throw new DomainException("The attempt could not be read back.");
    }
}

public sealed record FinalizeExpiredAttemptsCommand(int Limit) : ICommand<int>;

internal sealed class FinalizeExpiredAttemptsHandler(IAssessmentRepository repository)
    : ICommandHandler<FinalizeExpiredAttemptsCommand, int>
{
    public async Task<int> HandleAsync(FinalizeExpiredAttemptsCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var expired = await repository
            .ListExpiredAttemptsAsync(DateTimeOffset.UtcNow, command.Limit, cancellationToken)
            .ConfigureAwait(false);

        var finalized = 0;

        foreach (var attempt in expired)
        {
            var exam = await repository.FindExamAsync(attempt.ExamId, cancellationToken).ConfigureAwait(false);

            if (exam is null)
            {
                continue;
            }

            if (await AttemptSheet.FinalizeAsync(repository, exam, attempt, cancellationToken).ConfigureAwait(false))
            {
                finalized++;
            }
        }

        if (finalized > 0)
        {
            await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return finalized;
    }
}

internal static class AttemptSheet
{
    public static async Task EnsureEnrolledAsync(
        ISchoolDirectory school,
        Guid studentUserId,
        Guid teachingAssignmentId,
        CancellationToken cancellationToken)
    {
        var assignments = await school
            .ListAssignmentsForUserAsync(studentUserId, "Student", cancellationToken)
            .ConfigureAwait(false);

        if (!assignments.Any(item => item.Id == teachingAssignmentId))
        {
            throw new ForbiddenException("This test was not set for your class.");
        }
    }

    public static async Task<(Exam Exam, Attempt Attempt)> LoadOwnAsync(
        IAssessmentRepository repository,
        Guid attemptId,
        Guid studentUserId,
        CancellationToken cancellationToken)
    {
        var attempt = await repository.FindAttemptAsync(attemptId, cancellationToken).ConfigureAwait(false)
            ?? throw new DomainException("Attempt not found.");

        if (attempt.StudentUserId != studentUserId)
        {
            throw new ForbiddenException("This attempt is not yours.");
        }

        var exam = await repository.FindExamAsync(attempt.ExamId, cancellationToken).ConfigureAwait(false)
            ?? throw new DomainException("Test not found.");

        return (exam, attempt);
    }

    public static Dictionary<Guid, (bool IsOpen, bool IsCorrect, int Points)> Outcome(
        Exam exam,
        Attempt attempt,
        IReadOnlyList<Question> questions)
    {
        var outcome = new Dictionary<Guid, (bool IsOpen, bool IsCorrect, int Points)>();

        foreach (var item in exam.Items)
        {
            var question = questions.SingleOrDefault(entry => entry.Id == item.QuestionId);

            if (question is null)
            {
                continue;
            }

            var given = attempt.Answers.SingleOrDefault(entry => entry.QuestionId == item.QuestionId);
            var selected = given?.SelectedOptionIds ?? [];

            outcome[item.QuestionId] =
                (question.IsOpen, question.IsAnsweredCorrectlyBy([.. selected]), item.Points);
        }

        return outcome;
    }

    public static async Task<bool> FinalizeAsync(
        IAssessmentRepository repository,
        Exam exam,
        Attempt attempt,
        CancellationToken cancellationToken)
    {
        if (attempt.IsSubmitted)
        {
            return false;
        }

        var questions = await repository
            .ListQuestionsAsync([.. exam.Items.Select(item => item.QuestionId)], cancellationToken)
            .ConfigureAwait(false);

        attempt.Submit(Outcome(exam, attempt, questions), DateTimeOffset.UtcNow);

        return true;
    }

    public static AttemptSheetDto Build(
        Exam exam,
        Attempt attempt,
        IReadOnlyList<Question> questions,
        string subjectName)
    {
        var byId = questions.ToDictionary(question => question.Id);
        var ordered = exam.ShuffleQuestions ? Shuffle(exam.Items, attempt.Id) : [.. exam.Items];
        var sheet = new List<ExamQuestionDto>(ordered.Count);

        foreach (var item in ordered)
        {
            if (!byId.TryGetValue(item.QuestionId, out var question))
            {
                continue;
            }

            var given = attempt.Answers.SingleOrDefault(entry => entry.QuestionId == item.QuestionId);

            sheet.Add(new ExamQuestionDto(
                question.Id,
                question.Kind.ToString(),
                question.Text,
                item.Points,
                [.. Order(question.Options, attempt.Id, exam.ShuffleOptions)
                    .Select(option => new ExamOptionDto(option.Id, option.Text))],
                given?.Text,
                given?.SelectedOptionIds ?? []));
        }

        var secondsLeft = (int)Math.Max(0, (attempt.Deadline - DateTimeOffset.UtcNow).TotalSeconds);

        return new AttemptSheetDto(
            attempt.Id,
            exam.Id,
            exam.Title,
            exam.Description,
            subjectName,
            attempt.Deadline,
            attempt.IsSubmitted ? 0 : secondsLeft,
            attempt.IsSubmitted,
            sheet);
    }

    private static List<T> Order<T>(IReadOnlyList<T> source, Guid seed, bool shuffled)
        where T : Entity =>
        shuffled ? Shuffle(source, seed) : [.. source];

    private static List<T> Shuffle<T>(IReadOnlyList<T> source, Guid seed)
        where T : Entity
    {
        var ordered = source
            .Select(entry => (Entry: entry, Key: Mix(seed, entry.Id)))
            .OrderBy(pair => pair.Key)
            .Select(pair => pair.Entry)
            .ToList();

        return ordered;
    }

    private static int Mix(Guid seed, Guid value)
    {
        Span<byte> buffer = stackalloc byte[32];
        seed.TryWriteBytes(buffer[..16]);
        value.TryWriteBytes(buffer[16..]);

        var hash = 17;

        foreach (var octet in buffer)
        {
            hash = unchecked((hash * 31) + octet);
        }

        return hash;
    }
}

public sealed record GetMyResultQuery(Guid ExamId, Guid StudentUserId) : IQuery<AttemptReviewDto>;

internal sealed class GetMyResultHandler(
    IAssessmentRepository repository,
    ISchoolDirectory school) : IQueryHandler<GetMyResultQuery, AttemptReviewDto>
{
    public async Task<AttemptReviewDto> HandleAsync(GetMyResultQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var attempt = await repository
            .FindAttemptOfStudentAsync(query.ExamId, query.StudentUserId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new DomainException("You have not taken this test.");

        if (!attempt.IsReleased)
        {
            throw new ForbiddenException("The result of this test has not been released yet.");
        }

        var exam = await repository.FindExamAsync(attempt.ExamId, cancellationToken).ConfigureAwait(false)
            ?? throw new DomainException("Test not found.");

        var questions = await repository
            .ListQuestionsAsync([.. exam.Items.Select(item => item.QuestionId)], cancellationToken)
            .ConfigureAwait(false);

        var byId = questions.ToDictionary(question => question.Id);
        var points = exam.Items.ToDictionary(item => item.QuestionId, item => item.Points);
        var assignment = await school.FindAssignmentAsync(exam.TeachingAssignmentId, cancellationToken)
            .ConfigureAwait(false);

        var answers = new List<ReviewedAnswerDto>(attempt.Answers.Count);

        foreach (var item in exam.Items.OrderBy(entry => entry.Position))
        {
            if (!byId.TryGetValue(item.QuestionId, out var question))
            {
                continue;
            }

            var given = attempt.Answers.SingleOrDefault(entry => entry.QuestionId == item.QuestionId);

            answers.Add(new ReviewedAnswerDto(
                question.Id,
                question.Kind.ToString(),
                question.Text,
                question.Explanation,
                points.GetValueOrDefault(item.QuestionId),
                given?.AwardedPoints ?? 0,
                given?.Feedback,
                given?.Text,
                given?.SelectedOptionIds ?? [],
                [.. question.Options
                    .OrderBy(option => option.Position)
                    .Select(option => new QuestionOptionDto(
                        option.Id, option.Text, option.IsCorrect, option.Position))]));
        }

        return new AttemptReviewDto(
            attempt.Id,
            exam.Id,
            exam.Title,
            assignment?.SubjectName ?? string.Empty,
            attempt.Score ?? 0,
            attempt.MaxScore,
            attempt.Mark!.Value,
            attempt.ReleasedAt!.Value,
            attempt.Feedback,
            answers);
    }
}
