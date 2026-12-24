using TaskHive.SharedKernel.Results;
using TaskHive.SharedKernel.ValueObjects;
using TaskHive.Work.Domain.Aggregates;
using TaskHive.Work.Domain.Entities;
using TaskHive.Work.Domain.ValueObjects;

namespace TaskHive.Work.UnitTests;

public class ProjectTeamTests
{
    private const string Outsider = "Outsider";

    private static readonly DateTimeOffset Now = new(2026, 12, 24, 9, 0, 0, TimeSpan.Zero);

    private readonly UserProfileId _manager = NewPerson();

    private readonly UserProfileId _member = NewPerson();

    private readonly UserProfileId _guest = NewPerson();

    private readonly UserProfileId _outsider = NewPerson();

    [Theory]
    [InlineData("Manager", "Limited", true)]
    [InlineData("Member", "Limited", true)]
    [InlineData("Guest", "Limited", true)]
    [InlineData(Outsider, "Limited", false)]
    [InlineData(Outsider, "Open", true)]
    public void Seeing_a_project(string actor, string access, bool expected) =>
        Assert.Equal(expected, Team(access).CanSee(Person(actor)));

    [Theory]
    [InlineData("Manager", null)]
    [InlineData("Member", ErrorType.Forbidden)]
    [InlineData("Guest", ErrorType.Forbidden)]
    [InlineData(Outsider, ErrorType.Forbidden)]
    public void Only_a_manager_changes_the_details_the_access_and_the_state(string actor, ErrorType? expected)
    {
        var team = Team("Open");

        Assert.Equal(expected, team.CheckEdit(Person(actor), true, null, null).Error?.Type);
        Assert.Equal(expected, team.CheckEdit(Person(actor), false, ProjectAccess.Limited, null).Error?.Type);
        Assert.Equal(expected, team.CheckEdit(Person(actor), false, null, ProjectState.Ended).Error?.Type);
    }

    [Theory]
    [InlineData("Member")]
    [InlineData("Guest")]
    [InlineData(Outsider)]
    public void An_edit_that_changes_nothing_is_allowed(string actor) =>
        Assert.True(Team("Open").CheckEdit(Person(actor), false, null, null).IsSuccess);

    [Fact]
    public void A_hidden_project_is_not_found_whatever_the_action()
    {
        var team = Team("Limited");

        Assert.Equal(ProjectTeam.NotFound, team.CheckEdit(_outsider, false, null, null).Error);
        Assert.Equal(ProjectTeam.NotFound, team.CheckEdit(_outsider, true, null, null).Error);
        Assert.Equal(ProjectTeam.NotFound, team.CheckDelete(_outsider).Error);
        Assert.Equal(ProjectTeam.NotFound, team.CheckAdd(_outsider, _outsider, ProjectRole.Member).Error);
        Assert.Equal(ProjectTeam.NotFound, team.CheckRoleChange(_outsider, _member, ProjectRole.Guest).Error);
        Assert.Equal(ProjectTeam.NotFound, team.CheckRemove(_outsider, _member).Error);
    }

    [Fact]
    public void An_ended_project_rejects_edits_unless_they_come_with_the_restore()
    {
        var team = Team("Open", "Ended");

        Assert.Equal(ErrorType.Conflict, team.CheckEdit(_manager, true, null, null).Error?.Type);
        Assert.Equal(ErrorType.Conflict, team.CheckEdit(_manager, false, ProjectAccess.Limited, null).Error?.Type);
        Assert.True(team.CheckEdit(_manager, false, null, ProjectState.Active).IsSuccess);
        Assert.True(team.CheckEdit(_manager, true, ProjectAccess.Limited, ProjectState.Active).IsSuccess);
        Assert.True(Team("Open").CheckEdit(_manager, true, null, ProjectState.Ended).IsSuccess);
    }

    [Fact]
    public void A_project_becomes_private_only_when_the_manager_is_alone()
    {
        var alone = new ProjectTeam(ProjectWith("Open", "Active"), [MemberWith(_manager, ProjectRole.Manager)]);

        Assert.Equal(ErrorType.Conflict, Team("Open").CheckEdit(_manager, false, ProjectAccess.Private, null).Error?.Type);
        Assert.True(alone.CheckEdit(_manager, false, ProjectAccess.Private, null).IsSuccess);
    }

    [Theory]
    [InlineData("Manager", "Ended", null)]
    [InlineData("Manager", "Active", ErrorType.Conflict)]
    [InlineData("Member", "Ended", ErrorType.Forbidden)]
    [InlineData("Guest", "Ended", ErrorType.Forbidden)]
    [InlineData(Outsider, "Ended", ErrorType.Forbidden)]
    public void Deleting_needs_a_manager_and_an_ended_project(string actor, string state, ErrorType? expected) =>
        Assert.Equal(expected, Team("Open", state).CheckDelete(Person(actor)).Error?.Type);

    [Theory]
    [InlineData("Manager", null)]
    [InlineData("Member", ErrorType.Forbidden)]
    [InlineData("Guest", ErrorType.Forbidden)]
    [InlineData(Outsider, ErrorType.Forbidden)]
    public void Only_a_manager_adds_someone_else(string actor, ErrorType? expected)
    {
        foreach (var role in new[] { ProjectRole.Manager, ProjectRole.Member, ProjectRole.Guest })
        {
            Assert.Equal(expected, Team("Open").CheckAdd(Person(actor), NewPerson(), role).Error?.Type);
        }
    }

    [Theory]
    [InlineData("Open", "Active", "Member", null)]
    [InlineData("Open", "Active", "Manager", ErrorType.Forbidden)]
    [InlineData("Open", "Active", "Guest", ErrorType.Forbidden)]
    [InlineData("Open", "Ended", "Member", ErrorType.Conflict)]
    [InlineData("Limited", "Active", "Member", ErrorType.NotFound)]
    public void Joining_is_for_open_active_projects_as_a_member(string access, string state, string role, ErrorType? expected) =>
        Assert.Equal(expected, Team(access, state).CheckAdd(_outsider, _outsider, ProjectRole.Create(role).Value).Error?.Type);

    [Fact]
    public void Nobody_is_added_twice_to_an_ended_project_or_to_a_private_one()
    {
        var ofOne = new ProjectTeam(ProjectWith("Private", "Active"), [MemberWith(_manager, ProjectRole.Manager)]);

        Assert.Equal(ErrorType.Conflict, Team("Limited").CheckAdd(_manager, _guest, ProjectRole.Member).Error?.Type);
        Assert.Equal(ErrorType.Conflict, Team("Limited", "Ended").CheckAdd(_manager, _outsider, ProjectRole.Member).Error?.Type);
        Assert.Equal(ErrorType.Conflict, ofOne.CheckAdd(_manager, _outsider, ProjectRole.Member).Error?.Type);
    }

    [Theory]
    [InlineData("Manager", null)]
    [InlineData("Member", ErrorType.Forbidden)]
    [InlineData("Guest", ErrorType.Forbidden)]
    [InlineData(Outsider, ErrorType.Forbidden)]
    public void Only_a_manager_changes_roles_also_in_an_ended_project(string actor, ErrorType? expected)
    {
        Assert.Equal(expected, Team("Open").CheckRoleChange(Person(actor), _guest, ProjectRole.Member).Error?.Type);
        Assert.Equal(expected, Team("Open", "Ended").CheckRoleChange(Person(actor), _guest, ProjectRole.Member).Error?.Type);
    }

    [Theory]
    [InlineData("Manager", null)]
    [InlineData("Member", ErrorType.Forbidden)]
    [InlineData(Outsider, ErrorType.Forbidden)]
    public void Only_a_manager_removes_someone_else(string actor, ErrorType? expected) =>
        Assert.Equal(expected, Team("Open").CheckRemove(Person(actor), _guest).Error?.Type);

    [Theory]
    [InlineData("Member", "Active")]
    [InlineData("Guest", "Active")]
    [InlineData("Member", "Ended")]
    public void Anyone_but_the_last_manager_can_leave(string actor, string state) =>
        Assert.True(Team("Limited", state).CheckRemove(Person(actor), Person(actor)).IsSuccess);

    [Fact]
    public void The_last_manager_can_be_neither_demoted_nor_removed()
    {
        var team = Team("Open");
        var second = MemberWith(NewPerson(), ProjectRole.Manager);
        var withTwo = new ProjectTeam(team.Project, [.. team.Members, second]);

        Assert.Equal(ErrorType.Conflict, team.CheckRoleChange(_manager, _manager, ProjectRole.Member).Error?.Type);
        Assert.Equal(ErrorType.Conflict, team.CheckRemove(_manager, _manager).Error?.Type);
        Assert.True(withTwo.CheckRoleChange(_manager, _manager, ProjectRole.Member).IsSuccess);
        Assert.True(withTwo.CheckRemove(second.UserProfileId, _manager).IsSuccess);
        Assert.True(withTwo.CheckRemove(_manager, _manager).IsSuccess);
    }

    [Fact]
    public void The_space_owner_joins_as_manager_when_the_last_manager_departs()
    {
        var team = Team("Private");
        var departing = team.MemberOf(_manager)!;

        var added = team.Depart(_manager, _outsider, Now);

        Assert.NotNull(added);
        Assert.Equal(team.Project.Id, added.ProjectId);
        Assert.Equal(_outsider, added.UserProfileId);
        Assert.Equal(ProjectRole.Manager, added.Role);
        Assert.Same(added, team.MemberOf(_outsider));
        Assert.True(departing.IsDeleted);
        Assert.Equal(Now, departing.DeletedAt);
        Assert.Null(team.MemberOf(_manager));
    }

    [Fact]
    public void A_space_owner_already_in_the_project_is_promoted_when_the_last_manager_departs()
    {
        var team = Team("Limited");

        var added = team.Depart(_manager, _guest, Now);

        Assert.Null(added);
        Assert.Equal(ProjectRole.Manager, team.MemberOf(_guest)?.Role);
        Assert.Null(team.MemberOf(_manager));
    }

    [Fact]
    public void Nobody_takes_over_when_a_manager_remains()
    {
        var team = Team("Limited");
        var departing = team.MemberOf(_member)!;

        var added = team.Depart(_member, _guest, Now);

        Assert.Null(added);
        Assert.Equal(ProjectRole.Guest, team.MemberOf(_guest)?.Role);
        Assert.True(departing.IsDeleted);
        Assert.Null(team.MemberOf(_member));
    }

    private static UserProfileId NewPerson() => new(Guid.NewGuid());

    private static Project ProjectWith(string access, string state) => new(new ProjectId(Guid.NewGuid()))
    {
        Name = ProjectName.Create("Garden").Value,
        Access = ProjectAccess.Create(access).Value,
        State = ProjectState.Create(state).Value,
    };

    private static ProjectMember MemberWith(UserProfileId person, ProjectRole role) =>
        new(new ProjectMemberId(Guid.NewGuid())) { UserProfileId = person, Role = role };

    private ProjectTeam Team(string access, string state = "Active") => new(
        ProjectWith(access, state),
        [MemberWith(_manager, ProjectRole.Manager), MemberWith(_member, ProjectRole.Member), MemberWith(_guest, ProjectRole.Guest)]);

    private UserProfileId Person(string actor) => actor switch
    {
        "Manager" => _manager,
        "Member" => _member,
        "Guest" => _guest,
        _ => _outsider,
    };
}
