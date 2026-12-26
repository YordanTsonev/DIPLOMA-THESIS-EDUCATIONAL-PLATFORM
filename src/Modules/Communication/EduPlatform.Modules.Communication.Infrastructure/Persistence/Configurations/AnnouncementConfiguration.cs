using EduPlatform.Modules.Communication.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EduPlatform.Modules.Communication.Infrastructure.Persistence.Configurations;

internal sealed class AnnouncementConfiguration : IEntityTypeConfiguration<Announcement>
{
    public void Configure(EntityTypeBuilder<Announcement> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("announcements");
        builder.HasKey(announcement => announcement.Id);

        builder.Property(announcement => announcement.AuthorUserId).IsRequired();
        builder.Property(announcement => announcement.AuthorName)
            .HasMaxLength(Announcement.MaxNameLength)
            .IsRequired();
        builder.Property(announcement => announcement.Audience).HasConversion<int>().IsRequired();
        builder.Property(announcement => announcement.SchoolClassId);
        builder.Property(announcement => announcement.SchoolClassName).HasMaxLength(Announcement.MaxNameLength);
        builder.Property(announcement => announcement.Title)
            .HasMaxLength(Announcement.MaxTitleLength)
            .IsRequired();
        builder.Property(announcement => announcement.Body)
            .HasMaxLength(Announcement.MaxBodyLength)
            .IsRequired();
        builder.Property(announcement => announcement.PublishedAt).IsRequired();
        builder.Property(announcement => announcement.RecipientCount).IsRequired();
        builder.Property(announcement => announcement.EditedAt);

        builder.HasIndex(announcement => announcement.PublishedAt);
        builder.HasIndex(announcement => announcement.SchoolClassId);
    }
}
