using Mediator;

using Microsoft.EntityFrameworkCore;

using TaskHive.SharedKernel.ValueObjects;
using TaskHive.Spaces.Contracts;
using TaskHive.Spaces.ReadModels;

namespace TaskHive.Spaces.Application.Queries;

public sealed class GetSpaceMembersHandler(ISpacesReadContext db) : IQueryHandler<GetSpaceMembersQuery, IReadOnlyList<SpaceMember>>
{
    public async ValueTask<IReadOnlyList<SpaceMember>> Handle(GetSpaceMembersQuery query, CancellationToken cancellationToken)
    {
        var spaceId = new SpaceId(query.SpaceId);
        var members = await (
                from membership in db.Memberships
                join profile in db.UserProfiles on membership.UserProfileId equals profile.Id
                where membership.SpaceId == spaceId
                select new { membership, profile })
            .ToListAsync(cancellationToken);

        return members
            .OrderBy(m => m.membership.Role.Rank)
            .ThenBy(m => m.membership.JoinedAt)
            .Select(m => new SpaceMember(
                m.profile.Id.Value,
                m.profile.Name,
                m.profile.Email,
                m.membership.Role.ToString(),
                m.membership.JoinedAt,
                m.profile.ExternalId == query.ExternalUserId))
            .ToList();
    }
}
