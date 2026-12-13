using Mediator;

using Microsoft.EntityFrameworkCore;

using TaskHive.SharedKernel.Results;
using TaskHive.SharedKernel.ValueObjects;
using TaskHive.Spaces.Contracts;
using TaskHive.Spaces.ReadModels;

namespace TaskHive.Spaces.Application.Queries;

public sealed class FindMySpaceHandler(MySpacesProvider mySpaces) : IQueryHandler<FindMySpaceQuery, Result<MySpace>>
{
    public async ValueTask<Result<MySpace>> Handle(FindMySpaceQuery query, CancellationToken cancellationToken)
    {
        var spaceId = new SpaceId(query.SpaceId);
        var space = await mySpaces.For(query.ExternalUserId).SingleOrDefaultAsync(s => s.Id == spaceId, cancellationToken);

        if (space is null)
        {
            return Error.NotFound($"Space {query.SpaceId} was not found.");
        }

        return space.ToContract();
    }
}
