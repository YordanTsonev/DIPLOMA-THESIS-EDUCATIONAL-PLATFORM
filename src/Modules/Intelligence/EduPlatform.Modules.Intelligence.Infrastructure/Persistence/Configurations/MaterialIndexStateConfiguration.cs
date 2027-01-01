using EduPlatform.Modules.Intelligence.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EduPlatform.Modules.Intelligence.Infrastructure.Persistence.Configurations;

internal sealed class MaterialIndexStateConfiguration : IEntityTypeConfiguration<MaterialIndexState>
{
    public void Configure(EntityTypeBuilder<MaterialIndexState> builder)
    {
        builder.ToTable("material_index_states");

        builder.HasKey(state => state.Id);

        builder.Property(state => state.Status).HasConversion<string>().HasMaxLength(20).IsRequired();

        builder.Property(state => state.Error).HasMaxLength(MaterialIndexState.MaxErrorLength);

        builder.HasIndex(state => state.MaterialId).IsUnique();
    }
}
