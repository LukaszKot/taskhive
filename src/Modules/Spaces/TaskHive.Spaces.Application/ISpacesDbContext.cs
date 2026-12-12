using Microsoft.EntityFrameworkCore;

using TaskHive.Spaces.Domain.Aggregates;
using TaskHive.Spaces.Domain.Entities;

namespace TaskHive.Spaces.Application;

public interface ISpacesDbContext
{
    DbSet<UserProfile> UserProfiles { get; }

    DbSet<Space> Spaces { get; }

    DbSet<SpaceMembership> Memberships { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
