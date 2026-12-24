using TaskHive.SharedKernel.Sync;
using TaskHive.SharedKernel.ValueObjects;
using TaskHive.Work.Domain.ValueObjects;

namespace TaskHive.Work.Domain.Entities;

public sealed class ProjectMember(ProjectMemberId id) : SyncedEntity
{
    public ProjectMemberId Id { get; private set; } = id;

    public ProjectId ProjectId { get; set; }

    public UserProfileId UserProfileId { get; set; }

    public ProjectRole Role { get; set; } = null!;

    public static ProjectMember CreateManager(ProjectId projectId, UserProfileId person, DateTimeOffset now)
    {
        var member = new ProjectMember(new ProjectMemberId(Guid.CreateVersion7(now)))
        {
            ProjectId = projectId,
            UserProfileId = person,
            Role = ProjectRole.Manager,
        };
        var stamp = Hlc.Server(now, null);
        member.Stamp(SyncFields.ProjectId, stamp);
        member.Stamp(SyncFields.UserProfileId, stamp);
        member.Stamp(SyncFields.Role, stamp);

        return member;
    }

    public void Promote(DateTimeOffset now)
    {
        Role = ProjectRole.Manager;
        Stamp(SyncFields.Role, Hlc.Server(now, FieldClocks.Of(SyncFields.Role)));
    }
}
