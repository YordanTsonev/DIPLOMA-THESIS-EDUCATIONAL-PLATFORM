using EduPlatform.BuildingBlocks.Infrastructure.Persistence;
using EduPlatform.Modules.Communication.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduPlatform.Modules.Communication.Infrastructure.Persistence;

public sealed class CommunicationDbContext(DbContextOptions<CommunicationDbContext> options)
    : ModuleDbContext(options)
{
    public const string SchemaName = "communication";

    public DbSet<Announcement> Announcements => Set<Announcement>();

    public DbSet<AnnouncementReply> Replies => Set<AnnouncementReply>();

    protected override string Schema => SchemaName;

    protected override bool HasOutbox => true;
}
