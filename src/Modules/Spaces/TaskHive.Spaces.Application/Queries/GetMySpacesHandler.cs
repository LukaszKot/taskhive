using Mediator;

using Microsoft.EntityFrameworkCore;

using TaskHive.Spaces.Contracts;

namespace TaskHive.Spaces.Application.Queries;

public sealed class GetMySpacesHandler(ISpacesDbContext db) : IQueryHandler<GetMySpacesQuery, IReadOnlyList<MySpace>>
{
    public async ValueTask<IReadOnlyList<MySpace>> Handle(GetMySpacesQuery query, CancellationToken cancellationToken)
    {
        var rows = await MySpaces.Of(db, query.ExternalUserId).ToListAsync(cancellationToken);

        return rows.Select(MySpaces.ToContract).ToList();
    }
}
