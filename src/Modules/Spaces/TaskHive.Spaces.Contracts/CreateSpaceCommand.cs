using Mediator;

using TaskHive.SharedKernel.Results;

namespace TaskHive.Spaces.Contracts;

public sealed record CreateSpaceCommand(string ExternalUserId, string Name, string? Emoji, string? Colour)
    : ICommand<Result<MySpace>>;
