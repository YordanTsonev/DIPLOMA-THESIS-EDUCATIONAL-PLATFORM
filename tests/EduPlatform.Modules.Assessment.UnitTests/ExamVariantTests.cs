using EduPlatform.BuildingBlocks.Domain;
using EduPlatform.Modules.Assessment.Domain;
using Shouldly;

namespace EduPlatform.Modules.Assessment.UnitTests;

public sealed class ExamVariantTests
{
    [Fact]
    public void A_new_test_keeps_the_order_it_was_written_in()
    {
        var exam = ExamTests.Create();

        exam.ShuffleQuestions.ShouldBeFalse();
        exam.ShuffleOptions.ShouldBeFalse();
    }

    [Fact]
    public void A_teacher_turns_the_variants_on()
    {
        var exam = ExamTests.Create();

        exam.SetVariants(shuffleQuestions: true, shuffleOptions: true);

        exam.ShuffleQuestions.ShouldBeTrue();
        exam.ShuffleOptions.ShouldBeTrue();
    }

    [Fact]
    public void The_two_switches_are_independent()
    {
        var exam = ExamTests.Create();

        exam.SetVariants(shuffleQuestions: true, shuffleOptions: false);

        exam.ShuffleQuestions.ShouldBeTrue();
        exam.ShuffleOptions.ShouldBeFalse();
    }

    [Fact]
    public void A_teacher_turns_the_variants_back_off()
    {
        var exam = ExamTests.Create();
        exam.SetVariants(shuffleQuestions: true, shuffleOptions: true);

        exam.SetVariants(shuffleQuestions: false, shuffleOptions: false);

        exam.ShuffleQuestions.ShouldBeFalse();
        exam.ShuffleOptions.ShouldBeFalse();
    }

    [Fact]
    public void A_published_test_no_longer_changes_its_variants()
    {
        var exam = ExamTests.Create();
        exam.AddItem(Guid.CreateVersion7(), 1);
        exam.Publish(null, null);

        Should.Throw<DomainException>(() => exam.SetVariants(shuffleQuestions: true, shuffleOptions: true));
    }
}
