using Microsoft.EntityFrameworkCore;

using TaskHive.SharedKernel;
using TaskHive.SharedKernel.ValueObjects;

namespace TaskHive.Spaces.Application;

public sealed class SpaceRemoval(ISpacesDbContext db, IEnumerable<ISpaceDataEraser> erasers)
{
    public async Task RemoveAsync(SpaceId spaceId, CancellationToken cancellationToken)
    {
        foreach (var eraser in erasers)
        {
            await eraser.EraseAsync(spaceId, cancellationToken);
        }

        await db.Spaces.Where(s => s.Id == spaceId).ExecuteDeleteAsync(cancellationToken);
    }
}
