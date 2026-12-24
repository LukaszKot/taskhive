using TaskHive.SharedKernel.ValueObjects;
using TaskHive.Sync;
using TaskHive.Work.Domain;
using TaskHive.Work.Domain.Aggregates;
using TaskHive.Work.Domain.Entities;
using TaskHive.Work.Domain.ValueObjects;

namespace TaskHive.Work.Infrastructure;

internal static class ProjectSyncTables
{
    public static readonly SyncTableDefinition<Project, ProjectId> Projects =
        new SyncTableDefinition<Project, ProjectId>("projects", id => new ProjectId(id), p => p.Id.Value, id => new Project(id))
            .Field<ProjectName, string?>(SyncFields.Name, p => p.Name, name => name.Value, ProjectName.Create, (p, name) => p.Name = name)
            .Field<ProjectPurpose?, string?>(SyncFields.Purpose, p => p.Purpose, purpose => purpose?.Value, ProjectPurpose.Create, (p, purpose) => p.Purpose = purpose)
            .Field<Colour, string?>(SyncFields.Colour, p => p.Colour, colour => colour.Value, Colour.Create, (p, colour) => p.Colour = colour)
            .Field<ProjectAccess, string?>(SyncFields.Access, p => p.Access, access => access.Value, ProjectAccess.Create, (p, access) => p.Access = access)
            .Field<ProjectState, string?>(SyncFields.State, p => p.State, state => state.Value, ProjectState.Create, (p, state) => p.State = state);

    public static readonly SyncTableDefinition<ProjectMember, ProjectMemberId> ProjectMembers =
        new SyncTableDefinition<ProjectMember, ProjectMemberId>("projectMembers", id => new ProjectMemberId(id), m => m.Id.Value, id => new ProjectMember(id))
            .Field<ProjectId, Guid>(SyncFields.ProjectId, m => m.ProjectId, id => id.Value, id => new ProjectId(id), (m, id) => m.ProjectId = id)
            .Field<UserProfileId, Guid>(SyncFields.UserProfileId, m => m.UserProfileId, id => id.Value, id => new UserProfileId(id), (m, id) => m.UserProfileId = id)
            .Field<ProjectRole, string?>(SyncFields.Role, m => m.Role, role => role.Value, ProjectRole.Create, (m, role) => m.Role = role);

    public static readonly SyncTableDefinition<ProjectPreference, ProjectPreferenceId> ProjectPreferences =
        new SyncTableDefinition<ProjectPreference, ProjectPreferenceId>("projectPreferences", id => new ProjectPreferenceId(id), p => p.Id.Value, id => new ProjectPreference(id))
            .Field<ProjectId, Guid>(SyncFields.ProjectId, p => p.ProjectId, id => id.Value, id => new ProjectId(id), (p, id) => p.ProjectId = id)
            .Field<UserProfileId, Guid>(SyncFields.UserProfileId, p => p.UserProfileId, id => id.Value, id => new UserProfileId(id), (p, id) => p.UserProfileId = id)
            .Field(SyncFields.Favourite, p => p.Favourite, (p, favourite) => p.Favourite = favourite)
            .Field(SyncFields.Following, p => p.Following, (p, following) => p.Following = following);
}
