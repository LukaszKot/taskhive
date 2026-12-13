using Mediator;

namespace TaskHive.Spaces.Contracts;

public sealed record GetMySpacesQuery(string ExternalUserId) : IQuery<IReadOnlyList<MySpace>>;
