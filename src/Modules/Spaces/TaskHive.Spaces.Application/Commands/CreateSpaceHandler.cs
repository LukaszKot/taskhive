using Mediator;

using Microsoft.EntityFrameworkCore;

using TaskHive.SharedKernel;
using TaskHive.SharedKernel.Results;
using TaskHive.Spaces.Application.Queries;
using TaskHive.Spaces.Contracts;
using TaskHive.Spaces.Domain.Aggregates;
using TaskHive.Spaces.Domain.ValueObjects;

namespace TaskHive.Spaces.Application.Commands;

public sealed class CreateSpaceHandler(ISpacesDbContext db, SpaceContext spaceContext, TimeProvider timeProvider)
    : ICommandHandler<CreateSpaceCommand, Result<MySpace>>
{
    public async ValueTask<Result<MySpace>> Handle(CreateSpaceCommand command, CancellationToken cancellationToken)
    {
        var owner = await db.UserProfiles.AsNoTracking()
            .SingleOrDefaultAsync(p => p.ExternalId == command.ExternalUserId, cancellationToken);
        if (owner is null)
        {
            return Error.NotFound("Sign up before creating a space.");
        }

        var colour = SpaceColours.Parse(command.Colour);
        if (!colour.IsSuccess)
        {
            return colour.Error!;
        }

        var space = Space.Create(command.Name, command.Emoji, colour.Value, owner, timeProvider.GetUtcNow());
        if (!space.IsSuccess)
        {
            return space.Error!;
        }

        spaceContext.Enter(space.Value.Id);
        db.Spaces.Add(space.Value);

        return space.Value.ToContract(SpaceRole.Owner);
    }
}
