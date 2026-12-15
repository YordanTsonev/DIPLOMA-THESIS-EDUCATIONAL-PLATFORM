using EduPlatform.Modules.Intelligence.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pgvector;

namespace EduPlatform.Modules.Intelligence.Infrastructure.Persistence.Configurations;

internal sealed class MaterialChunkConfiguration : IEntityTypeConfiguration<MaterialChunk>
{
    public void Configure(EntityTypeBuilder<MaterialChunk> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("material_chunks");
        builder.HasKey(chunk => chunk.Id);
        builder.Ignore(chunk => chunk.DomainEvents);
        builder.Ignore(chunk => chunk.IsEmbedded);

        builder.Property(chunk => chunk.MaterialId).IsRequired();
        builder.Property(chunk => chunk.TeachingAssignmentId).IsRequired();
        builder.Property(chunk => chunk.Index).IsRequired();
        builder.Property(chunk => chunk.Content).HasMaxLength(MaterialChunk.MaxContentLength).IsRequired();
        builder.Property(chunk => chunk.PageNumber);
        builder.Property(chunk => chunk.CreatedAt).IsRequired();

        builder.Property(chunk => chunk.Embedding)
            .HasColumnType($"vector({MaterialChunk.Dimensions})")
            .HasConversion(value => new Vector(value!), value => value.ToArray());

        builder.HasIndex(chunk => new { chunk.MaterialId, chunk.Index }).IsUnique();
        builder.HasIndex(chunk => chunk.TeachingAssignmentId);
    }
}
