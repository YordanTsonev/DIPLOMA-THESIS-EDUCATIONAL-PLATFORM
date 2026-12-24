using EduPlatform.BuildingBlocks.Application.Messaging;
using EduPlatform.Modules.Content.Contracts;
using EduPlatform.Modules.Intelligence.Application.Abstractions;
using EduPlatform.Modules.Intelligence.Application.UseCases;
using EduPlatform.Modules.Intelligence.Domain;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace EduPlatform.Modules.Intelligence.UnitTests;

internal sealed class FakeDispatcher(Func<Guid, Task<int>> index) : IDispatcher
{
    public List<Guid> Seen { get; } = [];

    public Task<TResult> SendAsync<TResult>(ICommand<TResult> command, CancellationToken cancellationToken = default)
    {
        var materialId = ((IndexMaterialCommand)(object)command).MaterialId;
        Seen.Add(materialId);

        return (Task<TResult>)(object)index(materialId);
    }

    public Task SendAsync(ICommand command, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task<TResult> QueryAsync<TResult>(IQuery<TResult> query, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();
}

internal sealed class FakeTextExtractor(bool supports, params string[] pages) : ITextExtractor
{
    public bool Supports(string fileName, string contentType) => supports;

    public Task<IReadOnlyList<ExtractedPage>> ExtractAsync(
        Stream content,
        string fileName,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ExtractedPage>>(
            [.. pages.Select((text, index) => new ExtractedPage(index + 1, text))]);
}

public sealed class IndexingTests
{
    private static readonly Guid AssignmentId = Guid.CreateVersion7();

    private readonly FakeIntelligenceRepository repository = new();
    private readonly FakeMaterialDirectory materials = new();

    [Fact]
    public async Task A_broken_file_does_not_stop_the_ones_after_it()
    {
        var broken = Store("broken.pdf");
        var good = Store("good.pdf");

        var dispatcher = new FakeDispatcher(materialId => materialId == broken
            ? throw new InvalidOperationException("broken pdf")
            : Task.FromResult(3));

        var added = await RunSweep(dispatcher);

        dispatcher.Seen.ShouldBe([broken, good]);
        added.ShouldBe(3);
    }

    [Fact]
    public async Task A_broken_file_is_remembered_with_its_reason()
    {
        var broken = Store("broken.pdf");

        await RunSweep(new FakeDispatcher(_ => throw new InvalidOperationException("broken pdf")));

        var state = repository.States.Single();
        state.MaterialId.ShouldBe(broken);
        state.Status.ShouldBe(MaterialIndexStatus.Failed);
        state.Attempts.ShouldBe(1);
        state.Error.ShouldBe("broken pdf");
    }

    [Fact]
    public async Task A_file_that_keeps_failing_is_left_alone_in_the_end()
    {
        Store("broken.pdf");
        var dispatcher = new FakeDispatcher(_ => throw new InvalidOperationException("broken pdf"));

        for (var sweep = 0; sweep < MaterialIndexState.MaxAttempts + 2; sweep++)
        {
            await RunSweep(dispatcher);
        }

        dispatcher.Seen.Count.ShouldBe(MaterialIndexState.MaxAttempts);
        repository.States.Single().ShouldRetry.ShouldBeFalse();
    }

    [Fact]
    public async Task A_shutdown_is_passed_on_instead_of_being_swallowed()
    {
        Store("good.pdf");
        using var source = new CancellationTokenSource();
        await source.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(
            () => RunSweep(new FakeDispatcher(_ => Task.FromResult(1)), source.Token));
    }

    [Fact]
    public async Task A_format_without_a_reader_is_marked_once_and_not_tried_again()
    {
        var materialId = Store("slides.pptx");
        materials.Files[materialId] = [1, 2, 3];

        var chunks = await RunOne(materialId, new FakeTextExtractor(false));

        chunks.ShouldBe(0);
        repository.States.Single().Status.ShouldBe(MaterialIndexStatus.Unsupported);
        repository.States.Single().ShouldRetry.ShouldBeFalse();
    }

    [Fact]
    public async Task A_file_without_readable_text_is_marked_empty()
    {
        var materialId = Store("scan.pdf");
        materials.Files[materialId] = [1, 2, 3];

        var chunks = await RunOne(materialId, new FakeTextExtractor(true, "   "));

        chunks.ShouldBe(0);
        repository.States.Single().Status.ShouldBe(MaterialIndexStatus.Empty);
    }

    [Fact]
    public async Task A_readable_file_is_marked_with_the_number_of_chunks()
    {
        var materialId = Store("lesson.pdf");
        materials.Files[materialId] = [1, 2, 3];

        var chunks = await RunOne(materialId, new FakeTextExtractor(true, "Дробите са части от цяло."));

        chunks.ShouldBeGreaterThan(0);
        repository.States.Single().Status.ShouldBe(MaterialIndexStatus.Indexed);
        repository.States.Single().ChunkCount.ShouldBe(chunks);
    }

    [Fact]
    public async Task Everything_left_behind_by_a_deleted_material_is_removed()
    {
        var kept = Store("kept.pdf");
        var deleted = Guid.CreateVersion7();

        repository.Chunks.Add(MaterialChunk.Create(kept, AssignmentId, 0, "остава"));
        repository.Chunks.Add(MaterialChunk.Create(deleted, AssignmentId, 0, "изтрит"));
        repository.Summaries.Add(MaterialSummary.Create(deleted, "обобщение", "aaa"));
        repository.States.Add(MaterialIndexState.Create(deleted));

        var removed = await new PruneDeletedMaterialsHandler(repository, materials)
            .HandleAsync(new PruneDeletedMaterialsCommand(), CancellationToken.None);

        removed.ShouldBe(1);
        repository.Summaries.ShouldBeEmpty();
        repository.States.ShouldBeEmpty();
        repository.Chunks.Single().MaterialId.ShouldBe(kept);
    }

    private Guid Store(string fileName)
    {
        var materialId = Guid.CreateVersion7();
        materials.Stored.Add(new StoredMaterialDto(
            materialId, AssignmentId, fileName, fileName, "application/pdf"));

        return materialId;
    }

    private Task<int> RunSweep(FakeDispatcher dispatcher, CancellationToken cancellationToken = default) =>
        new IndexNewMaterialsHandler(
                repository, materials, dispatcher, NullLogger<IndexNewMaterialsHandler>.Instance)
            .HandleAsync(new IndexNewMaterialsCommand(), cancellationToken);

    private Task<int> RunOne(Guid materialId, ITextExtractor extractor) =>
        new IndexMaterialHandler(repository, materials, [extractor])
            .HandleAsync(new IndexMaterialCommand(materialId), CancellationToken.None);
}
