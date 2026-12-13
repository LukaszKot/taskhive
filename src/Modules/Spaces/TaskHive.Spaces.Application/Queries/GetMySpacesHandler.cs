using Mediator;

using Microsoft.EntityFrameworkCore;

using TaskHive.Spaces.Contracts;
using TaskHive.Spaces.ReadModels;

namespace TaskHive.Spaces.Application.Queries;

public sealed class GetMySpacesHandler(MySpacesProvider mySpaces) : IQueryHandler<GetMySpacesQuery, IReadOnlyList<MySpace>>
{
    public async ValueTask<IReadOnlyList<MySpace>> Handle(GetMySpacesQuery query, CancellationToken cancellationToken)
    {
        var spaces = await mySpaces.For(query.ExternalUserId).ToListAsync(cancellationToken);

        return spaces.Select(space => space.ToContract()).ToList();
    }
}
