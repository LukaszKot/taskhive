using Microsoft.EntityFrameworkCore;

using TaskHive.SharedKernel;
using TaskHive.SharedKernel.Messaging;
using TaskHive.Spaces.Domain.Aggregates;
using TaskHive.Spaces.Domain.Entities;

namespace TaskHive.Spaces.Application;

public interface ISpacesDbContext : IUnitOfWork
{
    DbSet<UserProfile> UserProfiles { get; }

    DbSet<Space> Spaces { get; }

    DbSet<SpaceMembership> Memberships { get; }

    DbSet<OutboxMessage> OutboxMessages { get; }
}
