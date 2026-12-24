using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

using TaskHive.SharedKernel.ValueObjects;

namespace TaskHive.Persistence;

public sealed class UserProfileIdConverter()
    : ValueConverter<UserProfileId, Guid>(id => id.Value, value => new UserProfileId(value));
