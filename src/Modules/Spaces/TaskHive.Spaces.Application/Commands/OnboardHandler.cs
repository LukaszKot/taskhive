using Mediator;

using Microsoft.EntityFrameworkCore;

using TaskHive.SharedKernel;
using TaskHive.Spaces.Contracts;
using TaskHive.Spaces.Domain.Aggregates;

namespace TaskHive.Spaces.Application.Commands;

public sealed class OnboardHandler(ISpacesDbContext db, SpaceContext spaceContext, TimeProvider timeProvider)
    : ICommandHandler<OnboardCommand>
{
    public async ValueTask<Unit> Handle(OnboardCommand command, CancellationToken cancellationToken)
    {
        if (await ProfileExistsAsync(command.ExternalUserId, cancellationToken))
        {
            return Unit.Value;
        }

        var now = timeProvider.GetUtcNow();
        var profile = UserProfile.Create(command.ExternalUserId, command.Name, command.Email, now);
        var space = Space.CreatePersonal(profile, now);
        spaceContext.Enter(space.Id);
        db.UserProfiles.Add(profile);
        db.Spaces.Add(space);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            if (!await ProfileExistsAsync(command.ExternalUserId, CancellationToken.None))
            {
                throw;
            }

            db.ChangeTracker.Clear();
        }

        return Unit.Value;
    }

    private Task<bool> ProfileExistsAsync(string externalUserId, CancellationToken cancellationToken) =>
        db.UserProfiles.AsNoTracking().AnyAsync(p => p.ExternalId == externalUserId, cancellationToken);
}
