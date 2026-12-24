using Microsoft.EntityFrameworkCore;

using static TaskHive.Persistence.SpaceScopedDbContext;

namespace TaskHive.Spaces.ReadModels;

public sealed class MySpacesProvider(ISpacesReadContext db)
{
    public IQueryable<MySpaceReadModel> For(string externalUserId) =>
        from membership in db.Memberships.IgnoreQueryFilters([SpaceFilter])
        join profile in db.UserProfiles on membership.UserProfileId equals profile.Id
        join space in db.Spaces on membership.SpaceId equals space.Id
        where profile.ExternalId == externalUserId
        orderby space.CreatedAt
        select new MySpaceReadModel
        {
            Id = space.Id,
            Name = space.Name,
            Role = membership.Role,
            Emoji = space.Emoji,
            Colour = space.Colour,
            MemberId = profile.Id,
        };
}
