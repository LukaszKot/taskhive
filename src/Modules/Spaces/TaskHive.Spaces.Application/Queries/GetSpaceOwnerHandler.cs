using Mediator;

using Microsoft.EntityFrameworkCore;

using TaskHive.SharedKernel.ValueObjects;
using TaskHive.Spaces.Contracts;
using TaskHive.Spaces.Domain.ValueObjects;
using TaskHive.Spaces.ReadModels;

namespace TaskHive.Spaces.Application.Queries;

public sealed class GetSpaceOwnerHandler(ISpacesReadContext db) : IQueryHandler<GetSpaceOwnerQuery, Guid?>
{
    public async ValueTask<Guid?> Handle(GetSpaceOwnerQuery query, CancellationToken cancellationToken)
    {
        var spaceId = new SpaceId(query.SpaceId);
        var owner = await db.Memberships.SingleOrDefaultAsync(
            m => m.SpaceId == spaceId && m.Role == SpaceRole.Owner,
            cancellationToken);

        return owner?.UserProfileId.Value;
    }
}
