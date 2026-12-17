using Mediator;

using TaskHive.SharedKernel.Results;

namespace TaskHive.Spaces.Contracts;

public sealed record UpdateSpaceCommand(string ExternalUserId, Guid SpaceId, string Name, string? Emoji, string? Colour)
    : ICommand<Result<MySpace>>;
