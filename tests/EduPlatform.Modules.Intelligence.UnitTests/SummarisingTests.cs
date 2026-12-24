using EduPlatform.BuildingBlocks.Domain;
using EduPlatform.Modules.Content.Contracts;
using EduPlatform.Modules.Intelligence.Application.Abstractions;
using EduPlatform.Modules.Intelligence.Application.UseCases;
using EduPlatform.Modules.Intelligence.Domain;
using Shouldly;

namespace EduPlatform.Modules.Intelligence.UnitTests;

public sealed class SummarisingTests
{
    private static readonly Guid MaterialId = Guid.CreateVersion7();
    private static readonly Guid AssignmentId = Guid.CreateVersion7();
    private static readonly Guid UserId = Guid.CreateVersion7();

    private readonly FakeIntelligenceRepository repository = new();
    private readonly FakeMaterialDirectory materials = new();
    private readonly FakeSummaryGenerator generator = new();
    private readonly AiQuotaOptions quota = new() { DailyCallLimit = 20 };

    [Fact]
    public async Task A_deleted_material_is_not_summarised_from_what_is_left_behind()
    {
        GiveChunks("съдържание");
        repository.Summaries.Add(MaterialSummary.Create(MaterialId, "старо обобщение", "whatever"));

        await Should.ThrowAsync<DomainException>(() => Run());

        generator.SummariseCalls.ShouldBe(0);
    }

    [Fact]
    public async Task A_material_that_was_never_indexed_is_refused()
    {
        GiveMaterial();

        await Should.ThrowAsync<DomainException>(() => Run());

        generator.SummariseCalls.ShouldBe(0);
    }

    [Fact]
    public async Task A_material_of_another_teacher_is_refused()
    {
        GiveMaterial();
        GiveChunks("съдържание");

        await Should.ThrowAsync<ForbiddenException>(
            () => Run(new FakeSchoolDirectory(Guid.CreateVersion7())));

        generator.SummariseCalls.ShouldBe(0);
    }

    [Fact]
    public async Task A_summary_of_the_same_content_is_served_from_the_cache()
    {
        GiveMaterial();
        GiveChunks("съдържание");

        var first = await Run();
        var second = await Run();

        first.Text.ShouldBe(second.Text);
        generator.SummariseCalls.ShouldBe(1);
    }

    [Fact]
    public async Task Changed_content_is_summarised_again()
    {
        GiveMaterial();
        GiveChunks("първи вариант");
        await Run();

        repository.Chunks.Clear();
        GiveChunks("втори вариант");
        await Run();

        generator.SummariseCalls.ShouldBe(2);
        repository.Summaries.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Content_of_the_same_length_is_not_taken_for_the_same_content()
    {
        GiveMaterial();
        GiveChunks("аааа");
        await Run();

        repository.Chunks.Clear();
        GiveChunks("бббб");
        await Run();

        generator.SummariseCalls.ShouldBe(2);
    }

    [Fact]
    public async Task A_refusal_is_not_stored_as_a_summary()
    {
        GiveMaterial();
        GiveChunks("съдържание");
        generator.Next = SummaryResult.Failure("refusal", 12, 0);

        await Should.ThrowAsync<DomainException>(() => Run());

        repository.Summaries.ShouldBeEmpty();
    }

    [Fact]
    public async Task An_empty_answer_is_not_stored_as_a_summary()
    {
        GiveMaterial();
        GiveChunks("съдържание");
        generator.Next = SummaryResult.Failure("empty");

        await Should.ThrowAsync<DomainException>(() => Run());

        repository.Summaries.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_cut_off_answer_is_not_stored_as_a_summary()
    {
        GiveMaterial();
        GiveChunks("съдържание");
        generator.Next = SummaryResult.Failure("max-tokens", 20, 4000);

        await Should.ThrowAsync<DomainException>(() => Run());

        repository.Summaries.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_failed_call_is_still_counted_against_the_day()
    {
        GiveMaterial();
        GiveChunks("съдържание");
        generator.Next = SummaryResult.Failure("refusal", 12, 3);

        await Should.ThrowAsync<DomainException>(() => Run());

        repository.Usage.Single().Calls.ShouldBe(1);
        repository.Usage.Single().InputTokens.ShouldBe(12);
    }

    [Fact]
    public async Task Two_requests_for_one_material_pay_for_a_single_call()
    {
        GiveMaterial();
        GiveChunks("съдържание");

        var started = new TaskCompletionSource();
        var release = new TaskCompletionSource();
        generator.Before = async () =>
        {
            started.TrySetResult();
            await release.Task.ConfigureAwait(false);
        };

        var first = Run();
        await started.Task.ConfigureAwait(false);
        var second = Run();

        release.SetResult();
        await Task.WhenAll(first, second).ConfigureAwait(false);

        generator.SummariseCalls.ShouldBe(1);
        repository.Summaries.Count.ShouldBe(1);
    }

    [Fact]
    public async Task The_day_can_run_out()
    {
        GiveMaterial();
        GiveChunks("съдържание");

        var usage = AiUsage.Create(UserId, DateOnly.FromDateTime(DateTime.UtcNow));
        usage.Record(1, 1);
        repository.Usage.Add(usage);
        quota.DailyCallLimit = 1;

        await Should.ThrowAsync<ForbiddenException>(() => Run());

        generator.SummariseCalls.ShouldBe(0);
    }

    [Fact]
    public async Task A_long_material_is_summarised_in_parts_and_merged()
    {
        GiveMaterial();

        for (var index = 0; index < 120; index++)
        {
            repository.Chunks.Add(MaterialChunk.Create(
                MaterialId, AssignmentId, index, new string('я', MaterialChunk.MaxContentLength)));
        }

        var result = await Run();

        generator.SummariseCalls.ShouldBe(4);
        generator.CombineCalls.ShouldBe(1);
        result.Text.ShouldBe("слято обобщение");
    }

    private void GiveMaterial() =>
        materials.Stored.Add(new StoredMaterialDto(
            MaterialId, AssignmentId, "Дроби", "drobi.pdf", "application/pdf"));

    private void GiveChunks(string content) =>
        repository.Chunks.Add(MaterialChunk.Create(MaterialId, AssignmentId, 0, content));

    private Task<Contracts.MaterialSummaryDto> Run(FakeSchoolDirectory? school = null) =>
        new SummariseMaterialHandler(
                repository, generator, materials, school ?? new FakeSchoolDirectory(AssignmentId), quota)
            .HandleAsync(new SummariseMaterialQuery(MaterialId, UserId, "Teacher"), CancellationToken.None);
}
