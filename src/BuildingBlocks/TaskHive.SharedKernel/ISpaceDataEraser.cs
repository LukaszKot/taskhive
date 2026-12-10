namespace TaskHive.SharedKernel;

public interface ISpaceDataEraser
{
    Task EraseAsync(Guid spaceId, CancellationToken cancellationToken);
}
