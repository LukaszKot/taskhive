using Mediator;

using TaskHive.Spaces.Contracts;

namespace TaskHive.Spaces.Application.Queries;

public sealed class GetSpaceMembersHandler : IQueryHandler<GetSpaceMembersQuery, IReadOnlyList<SpaceMember>>
{
    public ValueTask<IReadOnlyList<SpaceMember>> Handle(GetSpaceMembersQuery query, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
