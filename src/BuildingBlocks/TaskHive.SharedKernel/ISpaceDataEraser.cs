using TaskHive.SharedKernel.ValueObjects;

namespace TaskHive.SharedKernel;

public interface ISpaceDataEraser
{
    Task EraseAsync(SpaceId spaceId, CancellationToken cancellationToken);
}
