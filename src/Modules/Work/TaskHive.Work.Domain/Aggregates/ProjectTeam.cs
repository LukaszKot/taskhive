using TaskHive.SharedKernel.Results;
using TaskHive.SharedKernel.ValueObjects;
using TaskHive.Work.Domain.Entities;
using TaskHive.Work.Domain.ValueObjects;

namespace TaskHive.Work.Domain.Aggregates;

public sealed class ProjectTeam(Project project, IReadOnlyCollection<ProjectMember> members)
{
    public static readonly Error NotFound = Error.NotFound("The project was not found.");

    private static readonly Error ManagersOnly = Error.Forbidden("Only a project manager can do this.");

    private static readonly Error WorkersOnly = Error.Forbidden("Only a project manager or member can do this.");

    private static readonly Error Ended = Error.Conflict("The project has ended. Restore it first.");

    private static readonly Error LastManager = Error.Conflict("The project needs a manager. Hand it over first.");

    private readonly List<ProjectMember> _members = [.. members];

    public Project Project => project;

    public IReadOnlyCollection<ProjectMember> Members => _members;

    public bool CanSee(UserProfileId person) => project.Access == ProjectAccess.Open || MemberOf(person) is not null;

    public ProjectMember? MemberOf(UserProfileId person) => _members.SingleOrDefault(m => m.UserProfileId == person);

    public Result CanEdit(UserProfileId actor, bool changesDetails, ProjectAccess? access, ProjectState? state)
    {
        if (!CanSee(actor))
        {
            return NotFound;
        }

        if (!changesDetails && access is null && state is null)
        {
            return Result.Success();
        }

        if (!IsManager(actor))
        {
            return ManagersOnly;
        }

        if ((changesDetails || access is not null) && project.State == ProjectState.Ended && state != ProjectState.Active)
        {
            return Ended;
        }

        return access == ProjectAccess.Private && _members.Count > 1
            ? Error.Conflict("Remove the other people before making the project private.")
            : Result.Success();
    }

    public Result CanDelete(UserProfileId actor)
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

    public Result CanAdd(UserProfileId actor, UserProfileId person, ProjectRole role)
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

    public Result CanChangeRole(UserProfileId actor, UserProfileId person, ProjectRole role)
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

    public Result CanRemove(UserProfileId actor, UserProfileId person)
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

    public ProjectMember? Depart(UserProfileId person, UserProfileId spaceOwner, DateTimeOffset now)
    {
        if (MemberOf(person) is not { } departing)
        {
            return null;
        }

        var newManager = IsLastManager(person) ? HandOverTo(spaceOwner, now) : null;
        departing.MarkDeleted(now);
        _members.Remove(departing);

        return newManager;
    }

    public bool CanWorkOnTasks(UserProfileId person) =>
        MemberOf(person)?.Role is { } role && role != ProjectRole.Guest;

    public Result CanChangeTasks(UserProfileId actor)
    {
        if (!CanSee(actor))
        {
            return NotFound;
        }

        if (!CanWorkOnTasks(actor))
        {
            return WorkersOnly;
        }

        return project.State == ProjectState.Ended ? Ended : Result.Success();
    }

    public Result CanDeleteTask(UserProfileId actor, TaskItem task, bool isSpaceOwnerOrAdmin, DateTimeOffset now) =>
        CanChangeTasks(actor).OnSuccessIf(
            !IsManager(actor) && !isSpaceOwnerOrAdmin && !task.WasJustCreatedBy(actor, now),
            () => Error.Forbidden("Only a project manager, a space admin or the author within 5 minutes can delete a task."));

    public UserProfileId ManagerToTakeOver(UserProfileId preferred) => IsManager(preferred)
        ? preferred
        : _members.Where(m => m.Role == ProjectRole.Manager).MinBy(m => m.Id.Value)!.UserProfileId;

    public UserProfileId HeirOfTasks(UserProfileId spaceOwner) =>
        CanWorkOnTasks(spaceOwner) ? spaceOwner : ManagerToTakeOver(spaceOwner);

    private bool IsManager(UserProfileId person) => MemberOf(person)?.Role == ProjectRole.Manager;

    private bool IsLastManager(UserProfileId person) =>
        IsManager(person) && _members.Count(m => m.Role == ProjectRole.Manager) == 1;

    private ProjectMember? HandOverTo(UserProfileId person, DateTimeOffset now)
    {
        if (MemberOf(person) is { } member)
        {
            member.Promote(now);

            return null;
        }

        var manager = ProjectMember.CreateManager(project.Id, person, now);
        _members.Add(manager);

        return manager;
    }
}
