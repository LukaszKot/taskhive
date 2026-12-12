using Mediator;

using Microsoft.EntityFrameworkCore;

using TaskHive.SharedKernel;
using TaskHive.SharedKernel.ValueObjects;
using TaskHive.Spaces.Contracts;

using static TaskHive.Persistence.SpaceScopedDbContext;

namespace TaskHive.Spaces.Application.Commands;

public sealed class DeleteSpaceHandler(ISpacesDbContext db, IEnumerable<ISpaceDataEraser> erasers)
    : ICommandHandler<DeleteSpaceCommand>
{
    public async ValueTask<Unit> Handle(DeleteSpaceCommand command, CancellationToken cancellationToken)
    {
        var spaceId = new SpaceId(command.SpaceId);

        foreach (var eraser in erasers)
        {
            await eraser.EraseAsync(spaceId, cancellationToken);
        }

        await db.Memberships.IgnoreQueryFilters([SpaceFilter])
            .Where(m => m.SpaceId == spaceId)
            .ExecuteDeleteAsync(cancellationToken);
        await db.Spaces.Where(s => s.Id == spaceId).ExecuteDeleteAsync(cancellationToken);

        return Unit.Value;
    }
}
