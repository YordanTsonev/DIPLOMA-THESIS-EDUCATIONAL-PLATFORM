using EduPlatform.BuildingBlocks.Domain;
using EduPlatform.Modules.SchoolStructure.Domain;
using Shouldly;

namespace EduPlatform.Modules.SchoolStructure.UnitTests;

public sealed class AcademicTermTests
{
    private static AcademicYear Year() =>
        AcademicYear.Create("2026/2027", new DateOnly(2026, 9, 15), new DateOnly(2027, 6, 30));

    [Fact]
    public void A_year_starts_without_terms()
    {
        var year = Year();

        year.HasTerms.ShouldBeFalse();
        year.TermFor(new DateOnly(2026, 10, 1)).ShouldBeNull();
    }

    [Fact]
    public void The_admin_sets_both_term_boundaries()
    {
        var year = Year();

        year.SetTerms(new DateOnly(2027, 2, 3), new DateOnly(2027, 2, 4));

        year.HasTerms.ShouldBeTrue();
        year.FirstTermEndsOn.ShouldBe(new DateOnly(2027, 2, 3));
        year.SecondTermStartsOn.ShouldBe(new DateOnly(2027, 2, 4));
    }

    [Fact]
    public void The_second_term_cannot_start_before_the_first_one_ends()
    {
        var year = Year();

        Should.Throw<DomainException>(() =>
            year.SetTerms(new DateOnly(2027, 2, 3), new DateOnly(2027, 1, 20)));
    }

    [Fact]
    public void The_first_term_cannot_end_before_the_year_starts()
    {
        var year = Year();

        Should.Throw<DomainException>(() =>
            year.SetTerms(new DateOnly(2026, 9, 1), new DateOnly(2027, 2, 4)));
    }

    [Fact]
    public void The_second_term_cannot_start_after_the_year_ends()
    {
        var year = Year();

        Should.Throw<DomainException>(() =>
            year.SetTerms(new DateOnly(2027, 2, 3), new DateOnly(2027, 7, 15)));
    }

    [Theory]
    [InlineData(2026, 9, 15, 1)]
    [InlineData(2026, 12, 20, 1)]
    [InlineData(2027, 2, 3, 1)]
    [InlineData(2027, 2, 4, 2)]
    [InlineData(2027, 5, 10, 2)]
    [InlineData(2027, 6, 30, 2)]
    public void A_date_inside_the_year_falls_in_its_term(int year, int month, int day, int expected)
    {
        var academicYear = Year();
        academicYear.SetTerms(new DateOnly(2027, 2, 3), new DateOnly(2027, 2, 4));

        academicYear.TermFor(new DateOnly(year, month, day)).ShouldBe(expected);
    }

    [Theory]
    [InlineData(2026, 8, 31)]
    [InlineData(2027, 7, 1)]
    public void A_date_outside_the_year_belongs_to_no_term(int year, int month, int day)
    {
        var academicYear = Year();
        academicYear.SetTerms(new DateOnly(2027, 2, 3), new DateOnly(2027, 2, 4));

        academicYear.TermFor(new DateOnly(year, month, day)).ShouldBeNull();
    }

    [Fact]
    public void A_date_in_the_gap_between_the_terms_belongs_to_no_term()
    {
        var year = Year();
        year.SetTerms(new DateOnly(2027, 1, 31), new DateOnly(2027, 2, 10));

        year.TermFor(new DateOnly(2027, 2, 5)).ShouldBeNull();
    }

    [Fact]
    public void Clearing_the_terms_leaves_the_year_without_them()
    {
        var year = Year();
        year.SetTerms(new DateOnly(2027, 2, 3), new DateOnly(2027, 2, 4));

        year.ClearTerms();

        year.HasTerms.ShouldBeFalse();
    }
}
