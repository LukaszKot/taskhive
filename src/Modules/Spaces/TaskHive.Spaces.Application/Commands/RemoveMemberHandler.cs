using Mediator;

using TaskHive.SharedKernel.Results;
using TaskHive.Spaces.Contracts;

namespace TaskHive.Spaces.Application.Commands;

public sealed class RemoveMemberHandler : ICommandHandler<RemoveMemberCommand, Result>
{
    public ValueTask<Result> Handle(RemoveMemberCommand command, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
