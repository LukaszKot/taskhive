using Mediator;

namespace TaskHive.Spaces.Contracts;

public sealed record DeleteSpaceCommand(Guid SpaceId) : ICommand;
