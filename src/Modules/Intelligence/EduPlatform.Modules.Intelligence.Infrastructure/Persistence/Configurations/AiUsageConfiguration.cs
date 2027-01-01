using EduPlatform.Modules.Intelligence.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EduPlatform.Modules.Intelligence.Infrastructure.Persistence.Configurations;

internal sealed class AiUsageConfiguration : IEntityTypeConfiguration<AiUsage>
{
    public void Configure(EntityTypeBuilder<AiUsage> builder)
    {
        builder.ToTable("ai_usage");

        builder.HasKey(usage => usage.Id);

        builder.HasIndex(usage => new { usage.UserId, usage.Day }).IsUnique();
    }
}
