using EduPlatform.Modules.Gradebook.Application.Abstractions;
using EduPlatform.Modules.Gradebook.Application.UseCases;
using Shouldly;

namespace EduPlatform.Modules.Gradebook.UnitTests;

public sealed class StandingTests
{
    private static readonly Guid Best = Guid.CreateVersion7();
    private static readonly Guid Middle = Guid.CreateVersion7();
    private static readonly Guid Worst = Guid.CreateVersion7();
    private static readonly Guid Ungraded = Guid.CreateVersion7();

    private static readonly Guid Maths = Guid.CreateVersion7();
    private static readonly Guid Reading = Guid.CreateVersion7();

    private static GradePointDto Point(Guid student, decimal value, int dayOfYear, Guid? subject = null) =>
        new(
            student,
            subject ?? Maths,
            value,
            new DateTimeOffset(new DateTime(2027, 1, 1).AddDays(dayOfYear - 1), TimeSpan.Zero));

    private static List<GradePointDto> Sample() =>
    [
        Point(Best, 6m, 1),
        Point(Best, 5m, 8),
        Point(Middle, 4m, 1),
        Point(Middle, 5m, 8),
        Point(Worst, 3m, 1),
    ];

    [Fact]
    public void An_average_is_rounded_to_two_places()
    {
        var averages = Standings.Averages([Point(Best, 5m, 1), Point(Best, 6m, 2), Point(Best, 6m, 3)]);

        averages[Best].ShouldBe(5.67m);
    }

    [Fact]
    public void The_highest_average_ranks_first()
    {
        var rank = Standings.Rank("9А", Best, [Best, Middle, Worst], Standings.Averages(Sample()), ranked: true);

        rank.Position.ShouldBe(1);
        rank.Total.ShouldBe(3);
        rank.Label.ShouldBe("9А");
    }

    [Fact]
    public void The_lowest_average_ranks_last()
    {
        Standings.Rank("9А", Worst, [Best, Middle, Worst], Standings.Averages(Sample()), ranked: true)
            .Position.ShouldBe(3);
    }

    [Fact]
    public void A_student_without_grades_has_no_position()
    {
        var rank = Standings.Rank(
            "9А", Ungraded, [Best, Middle, Worst, Ungraded], Standings.Averages(Sample()), ranked: true);

        rank.Position.ShouldBeNull();
        rank.Total.ShouldBe(3);
    }

    [Fact]
    public void The_youngest_grades_are_left_out_of_the_ranking()
    {
        Standings.Rank("2А", Best, [Best, Middle], Standings.Averages(Sample()), ranked: false)
            .Position.ShouldBeNull();
    }

    [Fact]
    public void A_running_average_counts_every_grade_so_far()
    {
        Standings.Measure([Point(Best, 6m, 1), Point(Best, 5m, 8)], 1, running: true).ShouldBe(5.5m);
    }

    [Fact]
    public void Every_subject_weighs_the_same_in_the_overall_average()
    {
        var points = new List<GradePointDto>
        {
            Point(Best, 6m, 1),
            Point(Best, 6m, 2),
            Point(Best, 6m, 3),
            Point(Best, 3m, 4, Reading),
        };

        Standings.Overall(points).ShouldBe(4.5m);
        Standings.Averages(points)[Best].ShouldBe(4.5m);
    }

    [Fact]
    public void A_count_is_spread_over_the_headcount()
    {
        Standings.Measure([Point(Best, 6m, 1), Point(Middle, 5m, 8), Point(Worst, 4m, 9)], 2, running: false)
            .ShouldBe(1.5m);
    }

    [Fact]
    public void Nothing_measured_is_nothing_shown()
    {
        Standings.Measure([], 5, running: true).ShouldBeNull();
        Standings.Measure([Point(Best, 6m, 1)], 0, running: false).ShouldBeNull();
    }

    [Fact]
    public void Weeks_step_seven_days_and_end_today()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var weeks = Standings.Weeks(today.AddDays(-21)).ToList();

        weeks.Count.ShouldBe(4);
        weeks[0].ShouldBe(today.AddDays(-21));
        weeks[1].ShouldBe(today.AddDays(-14));
        weeks[^1].ShouldBe(today);
    }

    [Fact]
    public void A_trend_grows_as_grades_arrive()
    {
        var day = DateOnly.FromDateTime(DateTime.UtcNow);
        var points = new List<GradePointDto>
        {
            new(Best, Maths, 6m, DateTime.UtcNow.AddDays(-20)),
            new(Best, Maths, 4m, DateTime.UtcNow.AddDays(-6)),
        };

        var trend = Standings.Trend(Best, [Best], [Best], points, day.AddDays(-21), running: true);

        trend[0].Student.ShouldBeNull();
        trend[1].Student.ShouldBe(6m);
        trend[^1].Student.ShouldBe(5m);
    }

    [Fact]
    public void A_trend_keeps_the_class_and_the_school_apart()
    {
        var day = DateOnly.FromDateTime(DateTime.UtcNow);
        var points = new List<GradePointDto>
        {
            new(Best, Maths, 6m, DateTime.UtcNow.AddDays(-3)),
            new(Worst, Maths, 2m, DateTime.UtcNow.AddDays(-3)),
        };

        var trend = Standings.Trend(Best, [Best], [Best, Worst], points, day.AddDays(-7), running: true);

        trend[^1].Student.ShouldBe(6m);
        trend[^1].ClassAverage.ShouldBe(6m);
        trend[^1].SchoolAverage.ShouldBe(4m);
    }
}
