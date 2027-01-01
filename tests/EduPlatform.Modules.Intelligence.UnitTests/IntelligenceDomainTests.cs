using EduPlatform.BuildingBlocks.Domain;
using EduPlatform.Modules.Intelligence.Domain;
using Shouldly;

namespace EduPlatform.Modules.Intelligence.UnitTests;

public sealed class MaterialSummaryTests
{
    private static readonly Guid MaterialId = Guid.CreateVersion7();

    [Fact]
    public void A_summary_needs_text()
    {
        Should.Throw<DomainException>(() => MaterialSummary.Create(MaterialId, "   ", "abc"));
    }

    [Fact]
    public void A_summary_needs_a_fingerprint()
    {
        Should.Throw<DomainException>(() => MaterialSummary.Create(MaterialId, "текст", " "));
    }

    [Fact]
    public void A_summary_matches_only_the_content_it_was_made_from()
    {
        var summary = MaterialSummary.Create(MaterialId, "текст", "aaa");

        summary.Matches("aaa").ShouldBeTrue();
        summary.Matches("bbb").ShouldBeFalse();
    }
}

public sealed class MaterialIndexStateTests
{
    private static readonly Guid MaterialId = Guid.CreateVersion7();

    [Fact]
    public void A_new_state_is_pending_and_not_retried()
    {
        var state = MaterialIndexState.Create(MaterialId);

        state.Status.ShouldBe(MaterialIndexStatus.Pending);
        state.ShouldRetry.ShouldBeFalse();
        state.IsDone.ShouldBeFalse();
    }

    [Fact]
    public void A_failure_counts_an_attempt_and_keeps_the_reason()
    {
        var state = MaterialIndexState.Create(MaterialId);

        state.MarkFailed("broken pdf");

        state.Status.ShouldBe(MaterialIndexStatus.Failed);
        state.Attempts.ShouldBe(1);
        state.Error.ShouldBe("broken pdf");
        state.ShouldRetry.ShouldBeTrue();
    }

    [Fact]
    public void A_material_is_given_up_on_after_the_last_attempt()
    {
        var state = MaterialIndexState.Create(MaterialId);

        for (var attempt = 0; attempt < MaterialIndexState.MaxAttempts; attempt++)
        {
            state.MarkFailed("broken pdf");
        }

        state.ShouldRetry.ShouldBeFalse();
    }

    [Fact]
    public void A_long_reason_is_cut_to_the_column_width()
    {
        var state = MaterialIndexState.Create(MaterialId);

        state.MarkFailed(new string('x', MaterialIndexState.MaxErrorLength + 50));

        state.Error!.Length.ShouldBe(MaterialIndexState.MaxErrorLength);
    }

    [Fact]
    public void A_successful_run_clears_the_earlier_error()
    {
        var state = MaterialIndexState.Create(MaterialId);
        state.MarkFailed("broken pdf");

        state.MarkIndexed(12);

        state.Status.ShouldBe(MaterialIndexStatus.Indexed);
        state.ChunkCount.ShouldBe(12);
        state.Error.ShouldBeNull();
        state.IsDone.ShouldBeTrue();
    }

    [Fact]
    public void An_unreadable_format_is_done_and_never_retried()
    {
        var state = MaterialIndexState.Create(MaterialId);

        state.MarkUnsupported();

        state.IsDone.ShouldBeTrue();
        state.ShouldRetry.ShouldBeFalse();
    }
}

public sealed class AiUsageTests
{
    private static readonly Guid UserId = Guid.CreateVersion7();

    private static readonly DateOnly Day = new(2026, 12, 24);

    [Fact]
    public void Usage_adds_up_over_the_day()
    {
        var usage = AiUsage.Create(UserId, Day);

        usage.Record(100, 40);
        usage.Record(60, 20);

        usage.Calls.ShouldBe(2);
        usage.InputTokens.ShouldBe(160);
        usage.OutputTokens.ShouldBe(60);
    }

    [Fact]
    public void The_day_runs_out_at_the_limit()
    {
        var usage = AiUsage.Create(UserId, Day);

        usage.Record(1, 1);
        usage.Record(1, 1);

        usage.HasRoom(3).ShouldBeTrue();
        usage.HasRoom(2).ShouldBeFalse();
    }

    [Fact]
    public void A_negative_token_count_is_rejected()
    {
        var usage = AiUsage.Create(UserId, Day);

        Should.Throw<DomainException>(() => usage.Record(-1, 0));
    }
}
