using Microsoft.EntityFrameworkCore;

using TaskHive.SharedKernel;
using TaskHive.SharedKernel.ValueObjects;

namespace TaskHive.Work.Infrastructure.Persistence;

internal sealed class WorkDataEraser(WorkDbContext db) : ISpaceDataEraser
{
    private static readonly string[] Filters = [WorkDbContext.SpaceFilter, WorkDbContext.NotDeletedFilter];

    public async Task EraseAsync(SpaceId spaceId, CancellationToken cancellationToken)
    {
        await db.Tasks.IgnoreQueryFilters(Filters).Where(t => t.SpaceId == spaceId).ExecuteDeleteAsync(cancellationToken);
        await db.ProjectPreferences.IgnoreQueryFilters(Filters).Where(p => p.SpaceId == spaceId).ExecuteDeleteAsync(cancellationToken);
        await db.ProjectMembers.IgnoreQueryFilters(Filters).Where(m => m.SpaceId == spaceId).ExecuteDeleteAsync(cancellationToken);
        await db.Projects.IgnoreQueryFilters(Filters).Where(p => p.SpaceId == spaceId).ExecuteDeleteAsync(cancellationToken);
    }
}
