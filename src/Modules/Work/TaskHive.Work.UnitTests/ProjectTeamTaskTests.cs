using TaskHive.SharedKernel.Results;
using TaskHive.SharedKernel.ValueObjects;
using TaskHive.Work.Domain.Aggregates;
using TaskHive.Work.Domain.Entities;
using TaskHive.Work.Domain.ValueObjects;

namespace TaskHive.Work.UnitTests;

public class ProjectTeamTaskTests
{
    private const string Outsider = "Outsider";

    private static readonly DateTimeOffset Now = new(2026, 12, 25, 9, 0, 0, TimeSpan.Zero);

    private readonly Dictionary<string, UserProfileId> _people = new()
    {
        ["Manager"] = new(Guid.NewGuid()),
        ["Member"] = new(Guid.NewGuid()),
        ["Guest"] = new(Guid.NewGuid()),
        [Outsider] = new(Guid.NewGuid()),
    };

    [Theory]
    [InlineData("Manager", null)]
    [InlineData("Member", null)]
    [InlineData("Guest", ErrorType.Forbidden)]
    [InlineData(Outsider, ErrorType.Forbidden)]
    public void Managers_and_members_work_on_tasks(string actor, ErrorType? expected)
    {
        Assert.Equal(expected is null, Team().CanWorkOnTasks(_people[actor]));
        Assert.Equal(expected, Team().CanChangeTasks(_people[actor]).Error?.Type);
    }

    [Theory]
    [InlineData("Manager", false, false, null)]
    [InlineData("Member", false, false, ErrorType.Forbidden)]
    [InlineData("Member", true, false, null)]
    [InlineData("Member", false, true, null)]
    [InlineData("Guest", true, true, ErrorType.Forbidden)]
    [InlineData(Outsider, true, true, ErrorType.Forbidden)]
    public void Deleting_is_for_managers_space_admins_who_work_here_and_the_author_at_first(
        string actor,
        bool isSpaceOwnerOrAdmin,
        bool isAuthor,
        ErrorType? expected)
    {
        var task = new TaskItem(new TaskId(Guid.NewGuid()));
        task.RecordCreation(isAuthor ? _people[actor] : new UserProfileId(Guid.NewGuid()), Now);

        Assert.Equal(expected, Team().CanDeleteTask(_people[actor], task, isSpaceOwnerOrAdmin, Now).Error?.Type);
    }

    [Fact]
    public void Tasks_of_an_ended_project_are_frozen()
    {
        var team = Team("Ended");
        var task = new TaskItem(new TaskId(Guid.NewGuid()));

        Assert.Equal(ErrorType.Conflict, team.CanChangeTasks(_people["Manager"]).Error?.Type);
        Assert.Equal(ErrorType.Conflict, team.CanDeleteTask(_people["Manager"], task, true, Now).Error?.Type);
        Assert.True(team.CanWorkOnTasks(_people["Member"]));
    }

    [Fact]
    public void Tasks_pass_to_the_preferred_manager_or_else_to_the_longest_standing_one()
    {
        var second = Member("Second", ProjectRole.Manager, Now.AddDays(1));
        var team = Team(others: second);

        Assert.Equal(second.UserProfileId, team.ManagerToTakeOver(second.UserProfileId));
        Assert.Equal(_people["Manager"], team.ManagerToTakeOver(_people["Member"]));
    }

    [Theory]
    [InlineData("Member", "Member")]
    [InlineData("Guest", "Manager")]
    [InlineData(Outsider, "Manager")]
    public void The_space_owner_inherits_tasks_only_where_they_can_work(string owner, string heir) =>
        Assert.Equal(_people[heir], Team().HeirOfTasks(_people[owner]));

    private ProjectMember Member(string name, ProjectRole role, DateTimeOffset joinedAt)
    {
        _people.TryAdd(name, new UserProfileId(Guid.NewGuid()));

        return new ProjectMember(new ProjectMemberId(Guid.CreateVersion7(joinedAt))) { UserProfileId = _people[name], Role = role };
    }

    private ProjectTeam Team(string state = "Active", params ProjectMember[] others)
    {
        var project = new Project(new ProjectId(Guid.NewGuid()))
        {
            Name = ProjectName.Create("Garden").Value,
            State = ProjectState.Create(state).Value,
        };

        return new ProjectTeam(
            project,
            [
                .. others,
                Member("Manager", ProjectRole.Manager, Now),
                Member("Member", ProjectRole.Member, Now.AddDays(-1)),
                Member("Guest", ProjectRole.Guest, Now.AddDays(-1)),
            ]);
    }
}
