using Mediator;

using Microsoft.EntityFrameworkCore;

using TaskHive.SharedKernel;
using TaskHive.SharedKernel.Messaging;
using TaskHive.SharedKernel.ValueObjects;
using TaskHive.Spaces.Contracts;
using TaskHive.Work.Domain.Aggregates;
using TaskHive.Work.Domain.Entities;

namespace TaskHive.Work.Application.Events;

public sealed class MemberDepartureHandler(
    IWorkDbContext db,
    ProjectTeams teams,
    ISender sender,
    SpaceContext spaceContext,
    TimeProvider timeProvider)
    : IIntegrationEventHandler<MemberLeftSpace>, IIntegrationEventHandler<MemberRemovedFromSpace>
{
    public Task HandleAsync(MemberLeftSpace integrationEvent, CancellationToken cancellationToken) =>
        HandleAsync(integrationEvent.SpaceId, integrationEvent.MemberId, cancellationToken);

    public Task HandleAsync(MemberRemovedFromSpace integrationEvent, CancellationToken cancellationToken) =>
        HandleAsync(integrationEvent.SpaceId, integrationEvent.MemberId, cancellationToken);

    private async Task HandleAsync(Guid spaceId, Guid memberId, CancellationToken cancellationToken)
    {
        spaceContext.Enter(new SpaceId(spaceId));
        var ownerId = await sender.Send(new GetSpaceOwnerQuery(spaceId), cancellationToken);
        if (ownerId is null || await sender.Send(new IsSpaceMemberQuery(spaceId, memberId), cancellationToken))
        {
            return;
        }

        var person = new UserProfileId(memberId);
        var owner = new UserProfileId(ownerId.Value);
        var now = timeProvider.GetUtcNow();

        foreach (var preference in await db.ProjectPreferences.Where(p => p.UserProfileId == person).ToListAsync(cancellationToken))
        {
            preference.MarkDeleted(now);
        }

        foreach (var membership in await db.ProjectMembers.Where(m => m.UserProfileId == person).ToListAsync(cancellationToken))
        {
            var team = await teams.FindAsync(membership.ProjectId, cancellationToken);
            if (team!.IsLastManager(person))
            {
                HandOver(team, owner, now);
            }

            membership.MarkDeleted(now);
            await teams.TouchAsync(team.Project, cancellationToken);
        }
    }

    private void HandOver(ProjectTeam team, UserProfileId owner, DateTimeOffset now)
    {
        if (team.MemberOf(owner) is { } member)
        {
            member.Promote(now);
        }
        else
        {
            db.ProjectMembers.Add(ProjectMember.CreateManager(team.Project.Id, owner, now));
        }
    }
}
