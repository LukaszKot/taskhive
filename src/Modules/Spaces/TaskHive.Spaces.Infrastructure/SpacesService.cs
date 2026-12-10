using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

using TaskHive.SharedKernel;
using TaskHive.SharedKernel.ValueObjects;
using TaskHive.Spaces.Contracts;
using TaskHive.Spaces.Domain.Aggregates;
using TaskHive.Spaces.Domain.ValueObjects;
using TaskHive.Spaces.Infrastructure.Persistence;

using static TaskHive.Persistence.SpaceScopedDbContext;

namespace TaskHive.Spaces.Infrastructure;

internal sealed class SpacesService(
    SpacesDbContext db,
    SpaceContext spaceContext,
    IEnumerable<ISpaceDataEraser> erasers,
    TimeProvider timeProvider) : ISpaces
{
    public async Task<IReadOnlyList<MySpace>> GetMySpacesAsync(string externalUserId, CancellationToken cancellationToken)
    {
        var spaces = await MySpaces(externalUserId).ToListAsync(cancellationToken);

        return spaces.Select(ToMySpace).ToList();
    }

    public async Task<MySpace?> FindMySpaceAsync(string externalUserId, Guid spaceId, CancellationToken cancellationToken)
    {
        var id = new SpaceId(spaceId);
        var space = await MySpaces(externalUserId).SingleOrDefaultAsync(s => s.Id == id, cancellationToken);

        return space is null ? null : ToMySpace(space);
    }

    public async Task OnboardAsync(string externalUserId, string? name, string? email, CancellationToken cancellationToken)
    {
        if (await db.UserProfiles.AnyAsync(p => p.ExternalId == externalUserId, cancellationToken))
        {
            return;
        }

        var now = timeProvider.GetUtcNow();
        var profile = UserProfile.Create(externalUserId, name, email, now);
        var space = Space.CreatePersonal(profile, now);
        spaceContext.Enter(space.Id);
        db.AddRange(profile, space);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException e) when (e.InnerException is SqlException { Number: 2601 or 2627 })
        {
        }
    }

    public async Task DeleteAsync(Guid spaceId, CancellationToken cancellationToken)
    {
        var id = new SpaceId(spaceId);

        foreach (var eraser in erasers)
        {
            await eraser.EraseAsync(id, cancellationToken);
        }

        await db.Memberships.IgnoreQueryFilters([SpaceFilter])
            .Where(m => m.SpaceId == id)
            .ExecuteDeleteAsync(cancellationToken);
        await db.Spaces.Where(s => s.Id == id).ExecuteDeleteAsync(cancellationToken);
    }

    private IQueryable<SpaceRow> MySpaces(string externalUserId) =>
        from membership in db.Memberships.IgnoreQueryFilters([SpaceFilter])
        join profile in db.UserProfiles on membership.UserProfileId equals profile.Id
        join space in db.Spaces on membership.SpaceId equals space.Id
        where profile.ExternalId == externalUserId
        orderby space.CreatedAt
        select new SpaceRow { Id = space.Id, Name = space.Name, Role = membership.Role };

    private static MySpace ToMySpace(SpaceRow space) => new(space.Id.Value, space.Name, space.Role.ToString());

    private sealed class SpaceRow
    {
        public required SpaceId Id { get; init; }

        public required string Name { get; init; }

        public required SpaceRole Role { get; init; }
    }
}
