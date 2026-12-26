using EduPlatform.BuildingBlocks.Domain;
using EduPlatform.Modules.Gradebook.Domain;
using Shouldly;

namespace EduPlatform.Modules.Gradebook.UnitTests;

public sealed class GradeTermTests
{
    private static readonly Guid StudentId = Guid.CreateVersion7();
    private static readonly Guid AssignmentId = Guid.CreateVersion7();
    private static readonly Guid TeacherId = Guid.CreateVersion7();

    private static Grade Give(int? termNumber) =>
        Grade.Give(
            StudentId,
            AssignmentId,
            5m,
            GradeKind.Current,
            GradeReason.Oral,
            TeacherId,
            null,
            termNumber);

    [Fact]
    public void A_grade_without_a_term_keeps_none()
    {
        Give(null).TermNumber.ShouldBeNull();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void A_grade_remembers_the_term_it_was_given_in(int termNumber)
    {
        Give(termNumber).TermNumber.ShouldBe(termNumber);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(-1)]
    public void A_school_year_has_only_a_first_and_a_second_term(int termNumber)
    {
        Should.Throw<DomainException>(() => Give(termNumber));
    }
}
