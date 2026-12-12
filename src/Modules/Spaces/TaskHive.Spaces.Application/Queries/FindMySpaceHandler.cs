using Mediator;

using Microsoft.EntityFrameworkCore;

using TaskHive.SharedKernel.ValueObjects;
using TaskHive.Spaces.Contracts;

namespace TaskHive.Spaces.Application.Queries;

public sealed class FindMySpaceHandler(ISpacesDbContext db) : IQueryHandler<FindMySpaceQuery, MySpace?>
{
    public async ValueTask<MySpace?> Handle(FindMySpaceQuery query, CancellationToken cancellationToken)
    {
        var spaceId = new SpaceId(query.SpaceId);
        var row = await MySpaces.Of(db, query.ExternalUserId).SingleOrDefaultAsync(s => s.Id == spaceId, cancellationToken);

        return row is null ? null : MySpaces.ToContract(row);
    }
}
