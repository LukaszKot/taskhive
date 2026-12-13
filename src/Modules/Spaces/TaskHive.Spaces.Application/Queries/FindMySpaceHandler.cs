using Mediator;

using Microsoft.EntityFrameworkCore;

using TaskHive.SharedKernel.ValueObjects;
using TaskHive.Spaces.Contracts;
using TaskHive.Spaces.ReadModels;

namespace TaskHive.Spaces.Application.Queries;

public sealed class FindMySpaceHandler(MySpacesProvider mySpaces) : IQueryHandler<FindMySpaceQuery, MySpace?>
{
    public async ValueTask<MySpace?> Handle(FindMySpaceQuery query, CancellationToken cancellationToken)
    {
        var spaceId = new SpaceId(query.SpaceId);
        var space = await mySpaces.For(query.ExternalUserId).SingleOrDefaultAsync(s => s.Id == spaceId, cancellationToken);

        return space?.ToContract();
    }
}
