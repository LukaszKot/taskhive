using Microsoft.EntityFrameworkCore;

using TaskHive.SharedKernel.ValueObjects;
using TaskHive.Spaces.Contracts;
using TaskHive.Spaces.Domain.ValueObjects;

using static TaskHive.Persistence.SpaceScopedDbContext;

namespace TaskHive.Spaces.Application.Queries;

internal static class MySpaces
{
    public static IQueryable<Row> Of(ISpacesDbContext db, string externalUserId) =>
        from membership in db.Memberships.IgnoreQueryFilters([SpaceFilter])
        join profile in db.UserProfiles on membership.UserProfileId equals profile.Id
        join space in db.Spaces on membership.SpaceId equals space.Id
        where profile.ExternalId == externalUserId
        orderby space.CreatedAt
        select new Row { Id = space.Id, Name = space.Name, Role = membership.Role };

    public static MySpace ToContract(Row row) => new(row.Id.Value, row.Name, row.Role.ToString());

    internal sealed class Row
    {
        public required SpaceId Id { get; init; }

        public required string Name { get; init; }

        public required SpaceRole Role { get; init; }
    }
}
