using Mediator;

using TaskHive.SharedKernel.Results;
using TaskHive.Spaces.Contracts;

namespace TaskHive.Spaces.Application.Commands;

public sealed class UpdateSpaceHandler : ICommandHandler<UpdateSpaceCommand, Result<MySpace>>
{
    public ValueTask<Result<MySpace>> Handle(UpdateSpaceCommand command, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
