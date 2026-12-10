using TaskHive.SharedKernel.ValueObjects;

namespace TaskHive.SharedKernel;

public interface ISpaceScoped
{
    SpaceId SpaceId { get; }
}
