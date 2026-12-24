using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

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
    ISpaceMembersProvider spaceMembers,
    SpaceContext spaceContext,
    TimeProvider timeProvider,
    ILogger<MemberDepartureHandler> logger)
    : IIntegrationEventHandler<MemberLeftSpace>, IIntegrationEventHandler<MemberRemovedFromSpace>
{
    public Task HandleAsync(MemberLeftSpace integrationEvent, CancellationToken cancellationToken) =>
        HandleAsync(integrationEvent.SpaceId, integrationEvent.MemberId, cancellationToken);

    public Task HandleAsync(MemberRemovedFromSpace integrationEvent, CancellationToken cancellationToken) =>
        HandleAsync(integrationEvent.SpaceId, integrationEvent.MemberId, cancellationToken);

    private async Task HandleAsync(Guid spaceId, Guid memberId, CancellationToken cancellationToken)
    {
        spaceContext.Enter(new SpaceId(spaceId));
        var ownerId = await spaceMembers.FindOwnerIdAsync(spaceId, cancellationToken);
        if (ownerId is null)
        {
            logger.LogInformation("Ignored the departure of member {MemberId}: space {SpaceId} no longer exists.", memberId, spaceId);
            return;
        }

        if (await spaceMembers.IsMemberAsync(spaceId, memberId, cancellationToken))
        {
            logger.LogInformation("Ignored the departure of member {MemberId}: they are a member of space {SpaceId} again.", memberId, spaceId);
            return;
        }

        var person = new UserProfileId(memberId);
        var preferences = await db.ProjectPreferences.Where(p => p.UserProfileId == person).ToListAsync(cancellationToken);
        var memberships = await db.ProjectMembers.Where(m => m.UserProfileId == person).ToListAsync(cancellationToken);
        if (preferences.Count == 0 && memberships.Count == 0)
        {
            logger.LogInformation("Ignored the departure of member {MemberId}: they have nothing in the projects of space {SpaceId}.", memberId, spaceId);
            return;
        }

        var owner = new UserProfileId(ownerId.Value);
        var now = timeProvider.GetUtcNow();

        foreach (var preference in preferences)
        {
            preference.MarkDeleted(now);
        }

        foreach (var membership in memberships)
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
