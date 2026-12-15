using Mediator;

using TaskHive.SharedKernel.Results;
using TaskHive.Spaces.Contracts;

namespace TaskHive.Spaces.Application.Commands;

public sealed class DeleteSpaceHandler : ICommandHandler<DeleteSpaceCommand, Result<Unit>>
{
    public ValueTask<Result<Unit>> Handle(DeleteSpaceCommand command, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
