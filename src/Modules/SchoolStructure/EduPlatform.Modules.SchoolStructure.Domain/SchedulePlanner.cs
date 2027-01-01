using EduPlatform.BuildingBlocks.Domain;

namespace EduPlatform.Modules.SchoolStructure.Domain;

public readonly record struct LessonNeed(Guid AssignmentId, Guid TeacherUserId, int Hours);

public readonly record struct Placement(Guid AssignmentId, DayOfWeek DayOfWeek, int Period);

public readonly record struct BusyCell(Guid TeacherUserId, DayOfWeek DayOfWeek, int Period);

public static class SchedulePlanner
{
    public static readonly DayOfWeek[] Days =
    [
        DayOfWeek.Monday,
        DayOfWeek.Tuesday,
        DayOfWeek.Wednesday,
        DayOfWeek.Thursday,
        DayOfWeek.Friday,
    ];

    public static int Capacity => Days.Length * SchoolPeriods.Count;

    public static IReadOnlyList<Placement> Fill(
        IReadOnlyCollection<LessonNeed> needs,
        IReadOnlyCollection<Placement> taken,
        IReadOnlyCollection<BusyCell> teacherBusy)
    {
        ArgumentNullException.ThrowIfNull(needs);
        ArgumentNullException.ThrowIfNull(taken);
        ArgumentNullException.ThrowIfNull(teacherBusy);

        var wanted = needs.Where(need => need.Hours > 0).ToList();

        if (wanted.Count == 0)
        {
            return [];
        }

        if (taken.Count + wanted.Sum(need => need.Hours) > Capacity)
        {
            throw new DomainException(
                $"The week has room for {Capacity} lessons and these do not fit.");
        }

        var usedByClass = taken
            .Select(placement => (placement.DayOfWeek, placement.Period))
            .ToHashSet();

        var usedByTeacher = teacherBusy
            .Select(cell => (cell.TeacherUserId, cell.DayOfWeek, cell.Period))
            .ToHashSet();

        var perDay = taken
            .GroupBy(placement => (placement.AssignmentId, placement.DayOfWeek))
            .ToDictionary(group => group.Key, group => group.Count());

        var load = taken
            .GroupBy(placement => placement.DayOfWeek)
            .ToDictionary(group => group.Key, group => group.Count());

        var remaining = wanted.ToDictionary(need => need.AssignmentId, need => need.Hours);
        var teachers = wanted.ToDictionary(need => need.AssignmentId, need => need.TeacherUserId);
        var placements = new List<Placement>();

        while (remaining.Values.Any(hours => hours > 0))
        {
            var assignmentId = remaining
                .Where(entry => entry.Value > 0)
                .OrderByDescending(entry => entry.Value)
                .ThenBy(entry => entry.Key)
                .First()
                .Key;

            var teacherUserId = teachers[assignmentId];

            var best = BestCell(assignmentId, teacherUserId, usedByClass, usedByTeacher, perDay, load);

            if (best is not { } free)
            {
                throw new DomainException("There is no free place left for every lesson.");
            }

            placements.Add(new Placement(assignmentId, free.Day, free.Period));

            usedByClass.Add((free.Day, free.Period));
            usedByTeacher.Add((teacherUserId, free.Day, free.Period));
            perDay[(assignmentId, free.Day)] = perDay.GetValueOrDefault((assignmentId, free.Day)) + 1;
            load[free.Day] = load.GetValueOrDefault(free.Day) + 1;
            remaining[assignmentId]--;
        }

        return placements;
    }

    private static (DayOfWeek Day, int Period)? BestCell(
        Guid assignmentId,
        Guid teacherUserId,
        HashSet<(DayOfWeek, int)> usedByClass,
        HashSet<(Guid, DayOfWeek, int)> usedByTeacher,
        Dictionary<(Guid, DayOfWeek), int> perDay,
        Dictionary<DayOfWeek, int> load)
    {
        (DayOfWeek Day, int Period)? best = null;
        var bestRank = (int.MaxValue, int.MaxValue, int.MaxValue);

        foreach (var day in Days)
        {
            for (var period = ScheduleSlot.MinPeriod; period <= SchoolPeriods.Count; period++)
            {
                if (usedByClass.Contains((day, period))
                    || usedByTeacher.Contains((teacherUserId, day, period)))
                {
                    continue;
                }

                var rank = (
                    perDay.GetValueOrDefault((assignmentId, day)),
                    load.GetValueOrDefault(day),
                    period);

                if (best is null || rank.CompareTo(bestRank) < 0)
                {
                    best = (day, period);
                    bestRank = rank;
                }
            }
        }

        return best;
    }
}
