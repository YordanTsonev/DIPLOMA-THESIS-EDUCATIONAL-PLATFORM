using EduPlatform.Modules.Identity.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EduPlatform.Modules.Identity.Infrastructure.Persistence.Configurations;

internal sealed class AccessKeyConfiguration : IEntityTypeConfiguration<AccessKey>
{
    public void Configure(EntityTypeBuilder<AccessKey> builder)
    {
        builder.ToTable("access_keys");

        builder.HasKey(key => key.Id);

        builder.Property(key => key.Name).IsRequired().HasMaxLength(AccessKey.MaxNameLength);

        builder.Property(key => key.KeyHash).IsRequired().HasMaxLength(128);

        builder.HasIndex(key => key.KeyHash).IsUnique();

        builder.HasIndex(key => key.UserId);
    }
}
