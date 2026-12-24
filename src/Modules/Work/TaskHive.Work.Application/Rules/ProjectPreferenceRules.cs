using System.Linq.Expressions;

using TaskHive.SharedKernel.Results;
using TaskHive.Sync;
using TaskHive.Work.Domain;
using TaskHive.Work.Domain.Aggregates;
using TaskHive.Work.Domain.Entities;

namespace TaskHive.Work.Application.Rules;

public sealed class ProjectPreferenceRules(IWorkDbContext db, ProjectTeams teams) : ISyncRules<ProjectPreference>
{
    public Expression<Func<ProjectPreference, bool>> VisibleTo(SyncCaller caller)
    {
        var projects = db.LiveProjectsVisibleTo(caller.MemberId);

        return preference => preference.UserProfileId == caller.MemberId && projects.Any(p => p.Id == preference.ProjectId);
    }

    public async Task<Result> CheckAsync(SyncWrite<ProjectPreference> write, CancellationToken cancellationToken)
    {
        var preference = write.Entity;
        var projectId = write.IsNew ? write.ValueAfter(SyncFields.ProjectId, preference.ProjectId) : preference.ProjectId;
        var person = write.IsNew ? write.ValueAfter(SyncFields.UserProfileId, preference.UserProfileId) : preference.UserProfileId;
        var team = await teams.FindAsync(projectId, cancellationToken);
        if (team is null || !team.CanSee(write.Caller.MemberId))
        {
            return ProjectTeam.NotFound;
        }

        if (person != write.Caller.MemberId)
        {
            return write.IsNew
                ? Error.Forbidden("You can set only your own preferences.")
                : ProjectTeam.NotFound;
        }

        if (write.IsNew)
        {
            var preferences = await teams.PreferencesOfAsync(projectId, cancellationToken);

            return preferences.Any(p => p.UserProfileId == person)
                ? Error.Conflict("You already have preferences for this project.")
                : Result.Success();
        }

        return write.Changes(SyncFields.ProjectId, SyncFields.UserProfileId)
            ? Error.Validation("A preference's project and person can't change.")
            : Result.Success();
    }

    public Task AppliedAsync(SyncWrite<ProjectPreference> write, CancellationToken cancellationToken)
    {
        if (!write.IsDelete && write.Changes(SyncFields.Favourite) && write.Entity.Favourite)
        {
            write.Entity.FollowFavourite(write.StampOf(SyncFields.Favourite));
        }

        return Task.CompletedTask;
    }
}
