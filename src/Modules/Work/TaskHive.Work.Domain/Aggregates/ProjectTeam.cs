using TaskHive.SharedKernel.Results;
using TaskHive.SharedKernel.ValueObjects;
using TaskHive.Work.Domain.Entities;
using TaskHive.Work.Domain.ValueObjects;

namespace TaskHive.Work.Domain.Aggregates;

public sealed class ProjectTeam(Project project, IReadOnlyCollection<ProjectMember> members)
{
    public static readonly Error NotFound = Error.NotFound("The project was not found.");

    private static readonly Error ManagersOnly = Error.Forbidden("Only a project manager can do this.");

    private static readonly Error Ended = Error.Conflict("The project has ended. Restore it first.");

    private static readonly Error LastManager = Error.Conflict("The project needs a manager. Hand it over first.");

    public Project Project => project;

    public IReadOnlyCollection<ProjectMember> Members => members;

    public bool CanSee(UserProfileId person) => project.Access == ProjectAccess.Open || MemberOf(person) is not null;

    public ProjectMember? MemberOf(UserProfileId person) => members.SingleOrDefault(m => m.UserProfileId == person);

    public bool IsLastManager(UserProfileId person) =>
        IsManager(person) && members.Count(m => m.Role == ProjectRole.Manager) == 1;

    public Result Edit(UserProfileId actor, bool changesDetails, ProjectAccess access, ProjectState state)
    {
        var changesAccess = access != project.Access;
        if (!CanSee(actor))
        {
            return NotFound;
        }

        if (!changesDetails && !changesAccess && state == project.State)
        {
            return Result.Success();
        }

        if (!IsManager(actor))
        {
            return ManagersOnly;
        }

        if ((changesDetails || changesAccess) && project.State == ProjectState.Ended && state == ProjectState.Ended)
        {
            return Ended;
        }

        return changesAccess && access == ProjectAccess.Private && members.Count > 1
            ? Error.Conflict("Remove the other people before making the project private.")
            : Result.Success();
    }

    public Result Delete(UserProfileId actor)
    {
        if (!CanSee(actor))
        {
            return NotFound;
        }

        if (!IsManager(actor))
        {
            return ManagersOnly;
        }

        return project.State == ProjectState.Ended
            ? Result.Success()
            : Error.Conflict("End the project before deleting it.");
    }

    public Result Add(UserProfileId actor, UserProfileId person, ProjectRole role)
    {
        if (!CanSee(actor))
        {
            return NotFound;
        }

        var isJoining = actor == person && role == ProjectRole.Member;
        if (!IsManager(actor) && !isJoining)
        {
            return ManagersOnly;
        }

        if (project.State == ProjectState.Ended)
        {
            return Ended;
        }

        if (MemberOf(person) is not null)
        {
            return Error.Conflict("This person is already in the project.");
        }

        return project.Access == ProjectAccess.Private
            ? Error.Conflict("Nobody can be added to a private project.")
            : Result.Success();
    }

    public Result ChangeRole(UserProfileId actor, UserProfileId person, ProjectRole role)
    {
        if (!CanSee(actor))
        {
            return NotFound;
        }

        if (!IsManager(actor))
        {
            return ManagersOnly;
        }

        return role != ProjectRole.Manager && IsLastManager(person) ? LastManager : Result.Success();
    }

    public Result Remove(UserProfileId actor, UserProfileId person)
    {
        if (!CanSee(actor))
        {
            return NotFound;
        }

        if (actor != person && !IsManager(actor))
        {
            return ManagersOnly;
        }

        return IsLastManager(person) ? LastManager : Result.Success();
    }

    private bool IsManager(UserProfileId person) => MemberOf(person)?.Role == ProjectRole.Manager;
}
