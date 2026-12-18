using Mediator;

using TaskHive.SharedKernel.Results;
using TaskHive.Spaces.Contracts;

namespace TaskHive.Spaces.Application.Commands;

public sealed class ChangeMemberRoleHandler : ICommandHandler<ChangeMemberRoleCommand, Result>
{
    public ValueTask<Result> Handle(ChangeMemberRoleCommand command, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
