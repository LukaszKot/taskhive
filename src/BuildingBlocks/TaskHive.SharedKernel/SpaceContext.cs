namespace TaskHive.SharedKernel;

public sealed class SpaceContext
{
    public Guid? SpaceId { get; private set; }

    public void Enter(Guid spaceId)
    {
        if (SpaceId is { } current && current != spaceId)
        {
            throw new InvalidOperationException($"The request is already scoped to space {current}.");
        }

        SpaceId = spaceId;
    }
}
