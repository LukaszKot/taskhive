using TaskHive.SharedKernel.ValueObjects;

namespace TaskHive.SharedKernel;

public sealed class SpaceContext
{
    public SpaceId? SpaceId { get; private set; }

    public UserProfileId? MemberId { get; private set; }

    public void Enter(SpaceId spaceId, UserProfileId? memberId = null)
    {
        if (SpaceId is { } current && current != spaceId)
        {
            throw new InvalidOperationException($"The request is already scoped to space {current.Value}.");
        }

        SpaceId = spaceId;
        MemberId = memberId;
    }
}
