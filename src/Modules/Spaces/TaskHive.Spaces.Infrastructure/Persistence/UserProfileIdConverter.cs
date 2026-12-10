using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

using TaskHive.Spaces.Domain.ValueObjects;

namespace TaskHive.Spaces.Infrastructure.Persistence;

internal sealed class UserProfileIdConverter()
    : ValueConverter<UserProfileId, Guid>(id => id.Value, value => new UserProfileId(value));
