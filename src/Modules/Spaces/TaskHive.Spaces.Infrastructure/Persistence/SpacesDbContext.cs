using Microsoft.EntityFrameworkCore;

using TaskHive.Persistence;
using TaskHive.SharedKernel;
using TaskHive.Spaces.Application;
using TaskHive.Spaces.Domain.Aggregates;
using TaskHive.Spaces.Domain.Entities;
using TaskHive.Spaces.Domain.ValueObjects;
using TaskHive.Spaces.ReadModels;

namespace TaskHive.Spaces.Infrastructure.Persistence;

public sealed class SpacesDbContext(DbContextOptions<SpacesDbContext> options, SpaceContext spaceContext)
    : SpaceScopedDbContext(options, spaceContext), ISpacesDbContext, ISpacesReadContext
{
    public const string Schema = "spaces";

    public DbSet<UserProfile> UserProfiles => Set<UserProfile>();

    public DbSet<Space> Spaces => Set<Space>();

    public DbSet<SpaceMembership> Memberships => Set<SpaceMembership>();

    IQueryable<UserProfile> ISpacesReadContext.UserProfiles => UserProfiles.AsNoTracking();

    IQueryable<Space> ISpacesReadContext.Spaces => Spaces.AsNoTracking();

    IQueryable<SpaceMembership> ISpacesReadContext.Memberships => Memberships.AsNoTracking();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);
        configurationBuilder.Properties<UserProfileId>().HaveConversion<UserProfileIdConverter>();
        configurationBuilder.Properties<SpaceName>().HaveConversion<SpaceNameConverter>();
        configurationBuilder.Properties<SpaceEmoji>().HaveConversion<SpaceEmojiConverter>();
        configurationBuilder.Properties<SpaceColour>().HaveConversion<SpaceColourConverter>();
        configurationBuilder.Properties<SpaceRole>().HaveConversion<SpaceRoleConverter>();
    }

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
            space.Property(s => s.Name).HasMaxLength(SpaceName.MaxLength);
            space.Property(s => s.Emoji).HasMaxLength(SpaceEmoji.MaxLength);
            space.Property(s => s.Colour).HasMaxLength(SpaceColour.MaxLength);
            space.Property(s => s.MembershipVersion).IsConcurrencyToken();
            space.HasMany(s => s.Memberships).WithOne().HasForeignKey(m => m.SpaceId);
        });

        modelBuilder.Entity<SpaceMembership>(membership =>
        {
            membership.HasKey(m => new { m.SpaceId, m.UserProfileId });
            membership.HasOne<UserProfile>().WithMany().HasForeignKey(m => m.UserProfileId);
            membership.Property(m => m.Role).HasMaxLength(SpaceRole.MaxLength);
        });

        base.OnModelCreating(modelBuilder);
    }
}
