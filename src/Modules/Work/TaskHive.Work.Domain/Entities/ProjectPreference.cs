using TaskHive.SharedKernel.Sync;
using TaskHive.SharedKernel.ValueObjects;
using TaskHive.Work.Domain.ValueObjects;

namespace TaskHive.Work.Domain.Entities;

public sealed class ProjectPreference(ProjectPreferenceId id) : SyncedEntity
{
    public ProjectPreferenceId Id { get; private set; } = id;

    public ProjectId ProjectId { get; set; }

    public UserProfileId UserProfileId { get; set; }

    public bool Favourite { get; set; }

    public bool Following { get; set; }

    public void FollowFavourite(Hlc stamp)
    {
        if (FieldClocks.Of(SyncFields.Following) is { } stored && stamp <= stored)
        {
            return;
        }

        Following = true;
        Stamp(SyncFields.Following, stamp);
    }
}
