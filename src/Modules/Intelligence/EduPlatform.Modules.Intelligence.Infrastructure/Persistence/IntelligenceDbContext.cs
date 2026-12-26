using EduPlatform.BuildingBlocks.Infrastructure.Persistence;
using EduPlatform.Modules.Intelligence.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduPlatform.Modules.Intelligence.Infrastructure.Persistence;

public sealed class IntelligenceDbContext(DbContextOptions<IntelligenceDbContext> options)
    : ModuleDbContext(options)
{
    public const string SchemaName = "intelligence";

    public DbSet<MaterialChunk> MaterialChunks => Set<MaterialChunk>();

    public DbSet<MaterialSummary> MaterialSummaries => Set<MaterialSummary>();

    public DbSet<MaterialIndexState> MaterialIndexStates => Set<MaterialIndexState>();

    public DbSet<AiUsage> AiUsage => Set<AiUsage>();

    protected override string Schema => SchemaName;
}
