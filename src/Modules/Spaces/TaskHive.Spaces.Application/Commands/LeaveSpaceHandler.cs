using Mediator;

using TaskHive.SharedKernel.Results;
using TaskHive.Spaces.Contracts;

namespace TaskHive.Spaces.Application.Commands;

public sealed class LeaveSpaceHandler : ICommandHandler<LeaveSpaceCommand, Result<Unit>>
{
    public ValueTask<Result<Unit>> Handle(LeaveSpaceCommand command, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
