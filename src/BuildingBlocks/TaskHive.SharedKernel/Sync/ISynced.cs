namespace TaskHive.SharedKernel.Sync;

public interface ISynced : ISpaceScoped
{
    FieldClocks FieldClocks { get; }

    bool IsDeleted { get; }

    DateTimeOffset? DeletedAt { get; }

    void Stamp(string field, Hlc stamp);

    void MarkDeleted(DateTimeOffset at);
}
