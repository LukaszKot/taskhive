using TaskHive.SharedKernel.Sync;
using TaskHive.SharedKernel.ValueObjects;

namespace TaskHive.Work.Domain.Entities;

public abstract class SyncedEntity : ISynced
{
    public SpaceId SpaceId { get; private set; }

    public FieldClocks FieldClocks { get; private set; } = FieldClocks.Empty;

    public bool IsDeleted { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public int Revision { get; private set; }

    public void Stamp(string field, Hlc stamp) => FieldClocks = FieldClocks.With(field, stamp);

    public void MarkDeleted(DateTimeOffset at)
    {
        IsDeleted = true;
        DeletedAt = at;
    }

    public void Touch() => Revision++;
}
