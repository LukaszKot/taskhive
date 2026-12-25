namespace TaskHive.Spaces.Contracts;

public interface ISpaceMembersProvider
{
    Task<Guid?> FindOwnerIdAsync(Guid spaceId, CancellationToken cancellationToken);

    Task<bool> IsMemberAsync(Guid spaceId, Guid memberId, CancellationToken cancellationToken);

    Task<bool> IsOwnerOrAdminAsync(Guid spaceId, Guid memberId, CancellationToken cancellationToken);
}
