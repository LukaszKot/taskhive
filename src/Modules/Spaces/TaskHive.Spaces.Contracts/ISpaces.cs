namespace TaskHive.Spaces.Contracts;

public interface ISpaces
{
    Task<IReadOnlyList<MySpace>> GetMySpacesAsync(string externalUserId, CancellationToken cancellationToken);

    Task<MySpace?> FindMySpaceAsync(string externalUserId, Guid spaceId, CancellationToken cancellationToken);

    Task OnboardAsync(string externalUserId, string? name, string? email, CancellationToken cancellationToken);

    Task DeleteAsync(Guid spaceId, CancellationToken cancellationToken);
}
