using Microsoft.EntityFrameworkCore;

using TaskHive.SharedKernel.ValueObjects;
using TaskHive.Spaces.Domain.Aggregates;
using TaskHive.Spaces.Domain.Entities;

namespace TaskHive.Spaces.Application;

internal static class CallerMembership
{
    public static async Task<(Space Space, SpaceMembership Caller)> LoadAsync(
        this ISpacesDbContext db,
        string externalUserId,
        Guid spaceId,
        CancellationToken cancellationToken)
    {
        var id = new SpaceId(spaceId);
        var profileId = await db.UserProfiles
            .Where(p => p.ExternalId == externalUserId)
            .Select(p => p.Id)
            .SingleAsync(cancellationToken);
        var space = await db.Spaces.Include(s => s.Memberships).SingleAsync(s => s.Id == id, cancellationToken);

        return (space, space.Memberships.Single(m => m.UserProfileId == profileId));
    }
}
