using Microsoft.EntityFrameworkCore;

using TaskHive.SharedKernel.ValueObjects;
using TaskHive.Spaces.Contracts;
using TaskHive.Spaces.Domain.ValueObjects;
using TaskHive.Spaces.ReadModels;

namespace TaskHive.Spaces.Application.Queries;

public sealed class SpaceMembersProvider(ISpacesReadContext db) : ISpaceMembersProvider
{
    public async Task<Guid?> FindOwnerIdAsync(Guid spaceId, CancellationToken cancellationToken)
    {
        var id = new SpaceId(spaceId);
        var owner = await db.Memberships.SingleOrDefaultAsync(m => m.SpaceId == id && m.Role == SpaceRole.Owner, cancellationToken);

        return owner?.UserProfileId.Value;
    }

    public Task<bool> IsMemberAsync(Guid spaceId, Guid memberId, CancellationToken cancellationToken)
    {
        var id = new SpaceId(spaceId);
        var member = new UserProfileId(memberId);

        return db.Memberships.AnyAsync(m => m.SpaceId == id && m.UserProfileId == member, cancellationToken);
    }

    public Task<bool> IsOwnerOrAdminAsync(Guid spaceId, Guid memberId, CancellationToken cancellationToken)
    {
        var id = new SpaceId(spaceId);
        var member = new UserProfileId(memberId);

        return db.Memberships.AnyAsync(
            m => m.SpaceId == id && m.UserProfileId == member && (m.Role == SpaceRole.Owner || m.Role == SpaceRole.Admin),
            cancellationToken);
    }
}
