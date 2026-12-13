using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

using TaskHive.SharedKernel;
using TaskHive.Spaces.Domain.Aggregates;
using TaskHive.Spaces.Domain.Entities;

namespace TaskHive.Spaces.Application;

public interface ISpacesDbContext : IUnitOfWork
{
    DbSet<UserProfile> UserProfiles { get; }

    DbSet<Space> Spaces { get; }

    DbSet<SpaceMembership> Memberships { get; }

    ChangeTracker ChangeTracker { get; }
}
