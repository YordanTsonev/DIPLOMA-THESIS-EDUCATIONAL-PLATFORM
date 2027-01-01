using EduPlatform.BuildingBlocks.Application.Messaging;
using EduPlatform.Modules.Content.Contracts;
using EduPlatform.Modules.Intelligence.Application.Abstractions;
using EduPlatform.Modules.Intelligence.Application.UseCases;
using EduPlatform.Modules.Intelligence.Domain;
using EduPlatform.Modules.SchoolStructure.Contracts;

namespace EduPlatform.Modules.Intelligence.UnitTests;

internal sealed class FakeIntelligenceRepository : IIntelligenceRepository
{
    public List<MaterialChunk> Chunks { get; } = [];

    public List<MaterialSummary> Summaries { get; } = [];

    public List<MaterialIndexState> States { get; } = [];

    public List<AiUsage> Usage { get; } = [];

    public int SaveCount { get; private set; }

    public Task<IReadOnlyList<MaterialChunk>> ListChunksAsync(
        Guid materialId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<MaterialChunk>>(
            [.. Chunks.Where(chunk => chunk.MaterialId == materialId).OrderBy(chunk => chunk.Index)]);

    public Task<IReadOnlyList<MaterialChunk>> ListPendingEmbeddingAsync(
        int limit,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<MaterialChunk>>([.. Chunks.Where(chunk => !chunk.IsEmbedded).Take(limit)]);

    public Task<IReadOnlyList<Guid>> ListIndexedMaterialIdsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Guid>>([.. Chunks.Select(chunk => chunk.MaterialId).Distinct()]);

    public Task<IReadOnlyList<Guid>> ListKnownMaterialIdsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Guid>>(
        [
            .. Chunks.Select(chunk => chunk.MaterialId)
                .Union(Summaries.Select(summary => summary.MaterialId))
                .Union(States.Select(state => state.MaterialId)),
        ]);

    public Task<IReadOnlyList<MaterialIndexState>> ListStatesAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<MaterialIndexState>>([.. States]);

    public Task<MaterialIndexState?> FindStateAsync(
        Guid materialId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(States.FirstOrDefault(state => state.MaterialId == materialId));

    public void AddState(MaterialIndexState state) => States.Add(state);

    public Task<AiUsage?> FindUsageAsync(
        Guid userId,
        DateOnly day,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Usage.FirstOrDefault(usage => usage.UserId == userId && usage.Day == day));

    public void AddUsage(AiUsage usage) => Usage.Add(usage);

    public Task<MaterialSummary?> FindSummaryAsync(
        Guid materialId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Summaries.FirstOrDefault(summary => summary.MaterialId == materialId));

    public void AddSummary(MaterialSummary summary) => Summaries.Add(summary);

    public void RemoveSummary(MaterialSummary summary) => Summaries.Remove(summary);

    public void AddRange(IReadOnlyCollection<MaterialChunk> chunks) => Chunks.AddRange(chunks);

    public void RemoveForMaterial(Guid materialId) => Chunks.RemoveAll(chunk => chunk.MaterialId == materialId);

    public Task RemoveAllForMaterialAsync(Guid materialId, CancellationToken cancellationToken = default)
    {
        Chunks.RemoveAll(chunk => chunk.MaterialId == materialId);
        Summaries.RemoveAll(summary => summary.MaterialId == materialId);
        States.RemoveAll(state => state.MaterialId == materialId);
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        SaveCount++;
        return Task.CompletedTask;
    }
}

internal sealed class FakeMaterialDirectory : IMaterialDirectory
{
    public List<StoredMaterialDto> Stored { get; } = [];

    public Dictionary<Guid, byte[]> Files { get; } = [];

    public Task<IReadOnlyList<StoredMaterialDto>> ListStoredAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<StoredMaterialDto>>([.. Stored]);

    public Task<StoredMaterialDto?> FindStoredAsync(
        Guid materialId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Stored.FirstOrDefault(material => material.Id == materialId));

    public Task<IReadOnlyList<Guid>> ListStoredIdsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Guid>>([.. Stored.Select(material => material.Id)]);

    public Task<IReadOnlyList<StoredMaterialDto>> ListStoredForAssignmentsAsync(
        IReadOnlyCollection<Guid> teachingAssignmentIds,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<StoredMaterialDto>>(
            [.. Stored.Where(material => teachingAssignmentIds.Contains(material.TeachingAssignmentId))]);

    public Task<Stream?> OpenAsync(Guid materialId, CancellationToken cancellationToken = default) =>
        Task.FromResult<Stream?>(
            Files.TryGetValue(materialId, out var bytes) ? new MemoryStream(bytes) : null);
}

internal sealed class FakeSummaryGenerator : ISummaryGenerator
{
    public int SummariseCalls { get; private set; }

    public int CombineCalls { get; private set; }

    public SummaryResult Next { get; set; } = SummaryResult.Success("обобщение", 10, 5);

    public Func<Task>? Before { get; set; }

    public async Task<SummaryResult> SummariseAsync(
        string title,
        IReadOnlyList<string> sections,
        CancellationToken cancellationToken = default)
    {
        SummariseCalls++;

        if (Before is not null)
        {
            await Before().ConfigureAwait(false);
        }

        return Next;
    }

    public Task<SummaryResult> CombineAsync(
        string title,
        IReadOnlyList<string> parts,
        CancellationToken cancellationToken = default)
    {
        CombineCalls++;
        return Task.FromResult(SummaryResult.Success("слято обобщение", 7, 3));
    }
}

internal sealed class FakeSchoolDirectory(params Guid[] assignmentIds) : ISchoolDirectory
{
    public Task<IReadOnlyList<TeachingAssignmentDto>> ListAssignmentsForUserAsync(
        Guid userId,
        string role,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<TeachingAssignmentDto>>(
        [
            .. assignmentIds.Select(id => new TeachingAssignmentDto(
                id, Guid.CreateVersion7(), "Мария Петрова", Guid.CreateVersion7(), "Математика",
                Guid.CreateVersion7(), "9А", 4)),
        ]);

    public Task<IReadOnlyList<ChildDto>> ListChildrenAsync(
        Guid parentUserId,
        CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<ChildDto>>([]);

    public Task<TeachingAssignmentDto?> FindAssignmentAsync(
        Guid id,
        CancellationToken cancellationToken = default) => Task.FromResult<TeachingAssignmentDto?>(null);

    public Task<IReadOnlyList<SubjectDto>> ListSubjectsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<SubjectDto>>([]);

    public Task<Guid?> FindClassOfStudentAsync(
        Guid studentUserId,
        CancellationToken cancellationToken = default) => Task.FromResult<Guid?>(null);

    public Task<Guid?> FindHomeroomTeacherOfClassAsync(
        Guid schoolClassId,
        CancellationToken cancellationToken = default) => Task.FromResult<Guid?>(null);

    public Task<IReadOnlyList<SchoolClassDto>> ListHomeroomClassesOfTeacherAsync(
        Guid teacherUserId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<SchoolClassDto>>([]);

    public Task<IReadOnlyList<TeachingAssignmentDto>> ListAssignmentsOfClassAsync(
        Guid schoolClassId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<TeachingAssignmentDto>>([]);

    public Task<IReadOnlyList<ClassStudentDto>> ListClassStudentsAsync(
        Guid schoolClassId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ClassStudentDto>>([]);

    public Task<SchoolClassDto?> FindClassAsync(
        Guid schoolClassId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<SchoolClassDto?>(null);

    public Task<IReadOnlyList<Guid>> ListStudentIdsOfGradeAsync(
        int grade,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Guid>>([]);

    public Task<IReadOnlyList<Guid>> ListStudentIdsOfSchoolAsync(
        int fromGrade,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Guid>>([]);

    public Task<IReadOnlyList<SchoolClassDto>> ListClassesAsync(
        Guid? academicYearId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<SchoolClassDto>>([]);

    public Task<IReadOnlyList<Guid>> ListParentIdsOfStudentsAsync(
        IReadOnlyCollection<Guid> studentUserIds,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Guid>>([]);

    public Task<AcademicYearDto?> FindCurrentAcademicYearAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<AcademicYearDto?>(null);

    public Task<int?> ResolveTermAsync(DateOnly day, CancellationToken cancellationToken = default) =>
        Task.FromResult<int?>(null);

    public Task<IReadOnlyList<int>> ListPeriodsOfAssignmentAsync(
        Guid teachingAssignmentId,
        DayOfWeek dayOfWeek,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<int>>([]);
}
