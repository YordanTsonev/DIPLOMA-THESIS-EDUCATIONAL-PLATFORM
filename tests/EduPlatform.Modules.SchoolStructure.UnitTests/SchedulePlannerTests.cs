using EduPlatform.BuildingBlocks.Domain;
using EduPlatform.Modules.SchoolStructure.Domain;
using Shouldly;

namespace EduPlatform.Modules.SchoolStructure.UnitTests;

public sealed class SchedulePlannerTests
{
    private static readonly Guid Maths = Guid.CreateVersion7();
    private static readonly Guid Bulgarian = Guid.CreateVersion7();
    private static readonly Guid Ivanova = Guid.CreateVersion7();
    private static readonly Guid Petrov = Guid.CreateVersion7();

    [Fact]
    public void Nothing_is_placed_when_nothing_is_wanted()
    {
        SchedulePlanner.Fill([], [], []).ShouldBeEmpty();
    }

    [Fact]
    public void Every_wanted_hour_is_placed()
    {
        var placements = SchedulePlanner.Fill(
            [new LessonNeed(Maths, Ivanova, 4), new LessonNeed(Bulgarian, Petrov, 3)],
            [],
            []);

        placements.Count(item => item.AssignmentId == Maths).ShouldBe(4);
        placements.Count(item => item.AssignmentId == Bulgarian).ShouldBe(3);
    }

    [Fact]
    public void Two_lessons_never_land_on_the_same_place()
    {
        var placements = SchedulePlanner.Fill(
            [new LessonNeed(Maths, Ivanova, 5), new LessonNeed(Bulgarian, Petrov, 5)],
            [],
            []);

        placements
            .Select(item => (item.DayOfWeek, item.Period))
            .Distinct()
            .Count()
            .ShouldBe(10);
    }

    [Fact]
    public void A_subject_is_spread_over_the_week_before_it_doubles_up()
    {
        var placements = SchedulePlanner.Fill([new LessonNeed(Maths, Ivanova, 5)], [], []);

        placements.Select(item => item.DayOfWeek).Distinct().Count().ShouldBe(5);
    }

    [Fact]
    public void A_sixth_hour_doubles_up_on_a_day()
    {
        var placements = SchedulePlanner.Fill([new LessonNeed(Maths, Ivanova, 6)], [], []);

        placements.GroupBy(item => item.DayOfWeek).Count(group => group.Count() == 2).ShouldBe(1);
    }

    [Fact]
    public void Days_start_at_the_first_period()
    {
        var placements = SchedulePlanner.Fill([new LessonNeed(Maths, Ivanova, 5)], [], []);

        placements.ShouldAllBe(item => item.Period == 1);
    }

    [Fact]
    public void A_place_that_is_taken_is_left_alone()
    {
        var taken = new[] { new Placement(Bulgarian, DayOfWeek.Monday, 1) };

        var placements = SchedulePlanner.Fill([new LessonNeed(Maths, Ivanova, 5)], taken, []);

        placements.ShouldNotContain(item => item.DayOfWeek == DayOfWeek.Monday && item.Period == 1);
    }

    [Fact]
    public void A_busy_teacher_is_not_booked_twice()
    {
        var busy = Enumerable
            .Range(1, 8)
            .Select(period => new BusyCell(Ivanova, DayOfWeek.Monday, period))
            .ToList();

        var placements = SchedulePlanner.Fill([new LessonNeed(Maths, Ivanova, 4)], [], busy);

        placements.ShouldNotContain(item => item.DayOfWeek == DayOfWeek.Monday);
    }

    [Fact]
    public void Another_teacher_may_use_the_same_hour_elsewhere()
    {
        var busy = new[] { new BusyCell(Petrov, DayOfWeek.Monday, 1) };

        var placements = SchedulePlanner.Fill([new LessonNeed(Maths, Ivanova, 1)], [], busy);

        placements.Single().DayOfWeek.ShouldBe(DayOfWeek.Monday);
        placements.Single().Period.ShouldBe(1);
    }

    [Fact]
    public void Hours_already_placed_are_counted_out()
    {
        var needs = new[] { new LessonNeed(Maths, Ivanova, 0) };

        SchedulePlanner.Fill(needs, [new Placement(Maths, DayOfWeek.Monday, 1)], []).ShouldBeEmpty();
    }

    [Fact]
    public void A_week_that_is_too_full_is_rejected()
    {
        Should.Throw<DomainException>(() =>
            SchedulePlanner.Fill([new LessonNeed(Maths, Ivanova, 41)], [], []));
    }

    [Fact]
    public void Lessons_never_land_at_the_weekend()
    {
        var placements = SchedulePlanner.Fill([new LessonNeed(Maths, Ivanova, 20)], [], []);

        placements.ShouldNotContain(item =>
            item.DayOfWeek == DayOfWeek.Saturday || item.DayOfWeek == DayOfWeek.Sunday);
    }

    [Fact]
    public void A_teacher_with_no_room_left_is_reported()
    {
        var busy = SchedulePlanner.Days
            .SelectMany(day => Enumerable
                .Range(1, 8)
                .Select(period => new BusyCell(Ivanova, day, period)))
            .ToList();

        Should.Throw<DomainException>(() =>
            SchedulePlanner.Fill([new LessonNeed(Maths, Ivanova, 1)], [], busy));
    }
}
