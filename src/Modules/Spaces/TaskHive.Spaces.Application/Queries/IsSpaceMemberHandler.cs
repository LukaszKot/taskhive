using Mediator;

using Microsoft.EntityFrameworkCore;

using TaskHive.SharedKernel.ValueObjects;
using TaskHive.Spaces.Contracts;
using TaskHive.Spaces.ReadModels;

namespace TaskHive.Spaces.Application.Queries;

public sealed class IsSpaceMemberHandler(ISpacesReadContext db) : IQueryHandler<IsSpaceMemberQuery, bool>
{
    public async ValueTask<bool> Handle(IsSpaceMemberQuery query, CancellationToken cancellationToken)
    {
        var spaceId = new SpaceId(query.SpaceId);
        var memberId = new UserProfileId(query.MemberId);

        return await db.Memberships.AnyAsync(m => m.SpaceId == spaceId && m.UserProfileId == memberId, cancellationToken);
    }
}
