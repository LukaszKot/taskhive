using TaskHive.SharedKernel.Results;
using TaskHive.SharedKernel.ValueObjects;
using TaskHive.Work.Domain.Entities;
using TaskHive.Work.Domain.ValueObjects;

namespace TaskHive.Work.Domain.Aggregates;

public sealed class ProjectTeam(Project project, IReadOnlyCollection<ProjectMember> members)
{
    public static readonly Error NotFound = Error.NotFound("The project was not found.");

    public Project Project => project;

    public IReadOnlyCollection<ProjectMember> Members => members;

    public bool CanSee(UserProfileId person) => true;

    public Result Edit(UserProfileId actor, bool changesDetails, ProjectAccess access, ProjectState state) => Result.Success();

    public Result Delete(UserProfileId actor) => Result.Success();

    public Result Add(UserProfileId actor, UserProfileId person, ProjectRole role) => Result.Success();

    public Result ChangeRole(UserProfileId actor, UserProfileId person, ProjectRole role) => Result.Success();

    public Result Remove(UserProfileId actor, UserProfileId person) => Result.Success();
}
