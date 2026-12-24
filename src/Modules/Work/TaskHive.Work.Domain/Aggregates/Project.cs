using TaskHive.SharedKernel.ValueObjects;
using TaskHive.Work.Domain.Entities;
using TaskHive.Work.Domain.ValueObjects;

namespace TaskHive.Work.Domain.Aggregates;

public sealed class Project(ProjectId id) : SyncedEntity
{
    public ProjectId Id { get; private set; } = id;

    public ProjectName Name { get; set; } = null!;

    public ProjectPurpose? Purpose { get; set; }

    public Colour Colour { get; set; } = Colour.Blue;

    public ProjectAccess Access { get; set; } = ProjectAccess.Open;

    public ProjectState State { get; set; } = ProjectState.Active;
}
