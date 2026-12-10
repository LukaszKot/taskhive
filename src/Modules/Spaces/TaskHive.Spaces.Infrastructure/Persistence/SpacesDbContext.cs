using Microsoft.EntityFrameworkCore;

using TaskHive.Persistence;
using TaskHive.SharedKernel;
using TaskHive.Spaces.Domain;

namespace TaskHive.Spaces.Infrastructure.Persistence;

public sealed class SpacesDbContext(DbContextOptions<SpacesDbContext> options, SpaceContext spaceContext)
    : SpaceScopedDbContext(options, spaceContext)
{
    public const string Schema = "spaces";

    public DbSet<UserProfile> UserProfiles => Set<UserProfile>();

    public DbSet<Space> Spaces => Set<Space>();

    public DbSet<SpaceMembership> Memberships => Set<SpaceMembership>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<UserProfile>(profile =>
        {
            profile.Property(p => p.ExternalId).HasMaxLength(64);
            profile.HasIndex(p => p.ExternalId).IsUnique();
            profile.Property(p => p.Name).HasMaxLength(256);
            profile.Property(p => p.Email).HasMaxLength(320);
        });

        modelBuilder.Entity<Space>(space =>
        {
            space.Property(s => s.Name).HasMaxLength(100);
            space.HasMany(s => s.Memberships).WithOne().HasForeignKey(m => m.SpaceId);
        });

        modelBuilder.Entity<SpaceMembership>(membership =>
        {
            membership.HasKey(m => new { m.SpaceId, m.UserProfileId });
            membership.HasOne<UserProfile>().WithMany().HasForeignKey(m => m.UserProfileId);
            membership.Property(m => m.Role).HasConversion<string>().HasMaxLength(16);
        });

        base.OnModelCreating(modelBuilder);
    }
}
