using EduPlatform.BuildingBlocks.Application.Messaging;
using EduPlatform.BuildingBlocks.Domain;
using EduPlatform.Modules.Gradebook.Application.Abstractions;
using EduPlatform.Modules.Gradebook.Contracts;
using EduPlatform.Modules.SchoolStructure.Contracts;

namespace EduPlatform.Modules.Gradebook.Application.UseCases;

public sealed record GetStudentStandingQuery(
    Guid StudentUserId,
    Guid CallerUserId,
    string CallerRole,
    int Months) : IQuery<StudentStandingDto>;

internal sealed class GetStudentStandingHandler(
    IGradebookReadStore store,
    ISchoolDirectory school) : IQueryHandler<GetStudentStandingQuery, StudentStandingDto>
{
    private const int LowestRankedGrade = Standings.LowestRankedGrade;

    public async Task<StudentStandingDto> HandleAsync(
        GetStudentStandingQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        await EnsureMaySeeAsync(query, cancellationToken).ConfigureAwait(false);

        var classId = await school.FindClassOfStudentAsync(query.StudentUserId, cancellationToken)
            .ConfigureAwait(false) ?? throw new DomainException("This student is not in a class.");

        var schoolClass = await school.FindClassAsync(classId, cancellationToken).ConfigureAwait(false)
            ?? throw new DomainException("This class no longer exists.");

        var classmates = (await school.ListClassStudentsAsync(classId, cancellationToken).ConfigureAwait(false))
            .Select(student => student.StudentUserId)
            .ToList();

        var yearGroup = await school.ListStudentIdsOfGradeAsync(schoolClass.Grade, cancellationToken)
            .ConfigureAwait(false);

        var everyone = await school.ListStudentIdsOfSchoolAsync(LowestRankedGrade, cancellationToken)
            .ConfigureAwait(false);

        var points = (await store.ListCurrentGradePointsAsync(
            everyone.Union(classmates).Union(yearGroup).ToList(), cancellationToken)
            .ConfigureAwait(false)).ToList();

        var ranked = schoolClass.Grade >= LowestRankedGrade;
        var own = points.Where(point => point.StudentUserId == query.StudentUserId).ToList();
        var averages = Standings.Averages(points);

        var from = DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(-Math.Clamp(query.Months, 1, 12)));

        return new StudentStandingDto(
            averages.GetValueOrDefault(query.StudentUserId),
            own.Count,
            Standings.Rank(schoolClass.DisplayName, query.StudentUserId, classmates, averages, ranked),
            Standings.Rank($"{schoolClass.Grade}. клас", query.StudentUserId, yearGroup, averages, ranked),
            Standings.Rank("училището", query.StudentUserId, everyone, averages, ranked),
            Standings.Trend(query.StudentUserId, [.. classmates], [.. everyone], points, from, running: true),
            Standings.Trend(query.StudentUserId, [.. classmates], [.. everyone], points, from, running: false));
    }

    private async Task EnsureMaySeeAsync(GetStudentStandingQuery query, CancellationToken cancellationToken)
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

internal static class Standings
{
        internal const int LowestRankedGrade = 4;

    internal static StandingRankDto Rank(
        string label,
        Guid studentUserId,
        IReadOnlyCollection<Guid> pool,
        Dictionary<Guid, decimal> averages,
        bool ranked)
    {
        var scored = pool
            .Where(averages.ContainsKey)
            .OrderByDescending(student => averages[student])
            .ToList();

        if (!ranked || !scored.Contains(studentUserId))
        {
            return new StandingRankDto(label, null, scored.Count);
        }

        return new StandingRankDto(label, scored.IndexOf(studentUserId) + 1, scored.Count);
    }

    internal static Dictionary<Guid, decimal> Averages(List<GradePointDto> points) =>
        points
            .GroupBy(point => point.StudentUserId)
            .ToDictionary(group => group.Key, group => Overall(group));

    internal static decimal Overall(IEnumerable<GradePointDto> points) =>
        Math.Round(
            points
                .GroupBy(point => point.TeachingAssignmentId)
                .Average(subject => subject.Average(point => point.Value)),
            2,
            MidpointRounding.AwayFromZero);

    internal static List<TrendPointDto> Trend(
        Guid studentUserId,
        HashSet<Guid> classmates,
        HashSet<Guid> everyone,
        List<GradePointDto> points,
        DateOnly from,
        bool running)
    {
        var weeks = Weeks(from).ToList();
        var trend = new List<TrendPointDto>(weeks.Count);

        foreach (var week in weeks)
        {
            var upTo = points
                .Where(point => DateOnly.FromDateTime(point.GivenAt.UtcDateTime) <= week)
                .ToList();

            trend.Add(new TrendPointDto(
                week,
                Measure(upTo.Where(point => point.StudentUserId == studentUserId).ToList(), 1, running),
                Measure(upTo.Where(point => classmates.Contains(point.StudentUserId)).ToList(), classmates.Count, running),
                Measure(upTo.Where(point => everyone.Contains(point.StudentUserId)).ToList(), everyone.Count, running)));
        }

        return trend;
    }

    internal static decimal? Measure(List<GradePointDto> points, int headcount, bool running)
    {
        if (points.Count == 0 || headcount == 0)
        {
            return null;
        }

        if (!running)
        {
            return Math.Round((decimal)points.Count / headcount, 2, MidpointRounding.AwayFromZero);
        }

        return Math.Round(
            points.GroupBy(point => point.StudentUserId).Average(student => Overall(student)),
            2,
            MidpointRounding.AwayFromZero);
    }

    internal static IEnumerable<DateOnly> Weeks(DateOnly from)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var week = from;

        while (week < today)
        {
            yield return week;
            week = week.AddDays(7);
        }

        yield return today;
    }
}
