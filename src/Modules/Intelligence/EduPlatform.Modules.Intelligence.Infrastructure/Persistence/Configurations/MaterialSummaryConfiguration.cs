using EduPlatform.Modules.Intelligence.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EduPlatform.Modules.Intelligence.Infrastructure.Persistence.Configurations;

internal sealed class MaterialSummaryConfiguration : IEntityTypeConfiguration<MaterialSummary>
{
    public void Configure(EntityTypeBuilder<MaterialSummary> builder)
    {
        builder.ToTable("material_summaries");

        builder.HasKey(summary => summary.Id);

        builder.Property(summary => summary.Text).IsRequired();

        builder.Property(summary => summary.Fingerprint).IsRequired().HasMaxLength(64);

        builder.HasIndex(summary => summary.MaterialId).IsUnique();
    }
}
