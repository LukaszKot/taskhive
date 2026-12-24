using TaskHive.SharedKernel.ValueObjects;
using TaskHive.Spaces.Domain.ValueObjects;

namespace TaskHive.Spaces.Domain.Aggregates;

public sealed class UserProfile
{
    private UserProfile()
    {
    }

    public UserProfileId Id { get; private set; }

    public string ExternalId { get; private set; } = null!;

    public string? Name { get; private set; }

    public string? Email { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static UserProfile Create(string externalId, string? name, string? email, DateTimeOffset now) => new()
    {
        Id = new UserProfileId(Guid.CreateVersion7(now)),
        ExternalId = externalId,
        Name = name,
        Email = email,
        CreatedAt = now,
    };
}
