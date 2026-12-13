using Mediator;

using TaskHive.SharedKernel;

namespace TaskHive.Spaces.Contracts;

public sealed record OnboardCommand(string ExternalUserId, string? Name, string? Email) : ICommand, IIdempotentCommand;
