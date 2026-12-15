using Mediator;

using TaskHive.SharedKernel.Results;
using TaskHive.Spaces.Contracts;

namespace TaskHive.Spaces.Application.Commands;

public sealed class CreateSpaceHandler : ICommandHandler<CreateSpaceCommand, Result<MySpace>>
{
    public ValueTask<Result<MySpace>> Handle(CreateSpaceCommand command, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
