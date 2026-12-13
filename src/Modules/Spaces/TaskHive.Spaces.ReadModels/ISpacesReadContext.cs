using TaskHive.Spaces.Domain.Aggregates;
using TaskHive.Spaces.Domain.Entities;

namespace TaskHive.Spaces.ReadModels;

public interface ISpacesReadContext
{
    IQueryable<UserProfile> UserProfiles { get; }

    IQueryable<Space> Spaces { get; }

    IQueryable<SpaceMembership> Memberships { get; }
}
