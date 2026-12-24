using System.Linq.Expressions;

using TaskHive.SharedKernel.Results;
using TaskHive.SharedKernel.ValueObjects;
using TaskHive.Sync;
using TaskHive.Work.Domain;
using TaskHive.Work.Domain.Aggregates;
using TaskHive.Work.Domain.Entities;
using TaskHive.Work.Domain.ValueObjects;

namespace TaskHive.Work.Application.Rules;

public sealed class ProjectPreferenceRules(IWorkDbContext db, ProjectTeams teams) : ISyncRules<ProjectPreference>
{
    public Expression<Func<ProjectPreference, bool>> VisibleTo(SyncCaller caller)
    {
        var projects = db.LiveProjectsVisibleTo(caller.MemberId);

        return preference => preference.UserProfileId == caller.MemberId && projects.Any(p => p.Id == preference.ProjectId);
    }

    public async Task<Result> CanApplyAsync(SyncWrite<ProjectPreference> write, CancellationToken cancellationToken)
    {
        var preference = write.Entity;
        var projectId = write.IsNew ? write.ValueAfter(SyncFields.ProjectId, preference.ProjectId) : preference.ProjectId;
        var person = write.IsNew ? write.ValueAfter(SyncFields.UserProfileId, preference.UserProfileId) : preference.UserProfileId;
        Result visible = await teams.FindVisibleAsync(projectId, write.Caller.MemberId, cancellationToken);

        return await visible
            .OnSuccessIf(
                person != write.Caller.MemberId,
                () => write.IsNew ? Error.Forbidden("You can set only your own preferences.") : ProjectTeam.NotFound)
            .OnSuccessIf(
                !write.IsNew && write.HasChangesTo(SyncFields.ProjectId, SyncFields.UserProfileId),
                () => Error.Validation("A preference's project and person can't change."))
            .OnSuccessIfAsync(write.IsNew, () => MustBeFirstAsync(projectId, person, cancellationToken));
    }

    public Task AppliedAsync(SyncWrite<ProjectPreference> write, CancellationToken cancellationToken)
    {
        if (!write.IsDelete && write.HasChangesTo(SyncFields.Favourite) && write.Entity.Favourite)
        {
            write.Entity.FollowFavourite(write.StampOf(SyncFields.Favourite));
        }

        return Task.CompletedTask;
    }

    private async Task<Result> MustBeFirstAsync(ProjectId projectId, UserProfileId person, CancellationToken cancellationToken)
    {
        var preferences = await teams.PreferencesOfAsync(projectId, cancellationToken);

        return preferences.Any(p => p.UserProfileId == person)
            ? Error.Conflict("You already have preferences for this project.")
            : Result.Success();
    }
}
