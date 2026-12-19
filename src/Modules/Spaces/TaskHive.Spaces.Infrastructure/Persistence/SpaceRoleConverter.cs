using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

using TaskHive.Spaces.Domain.ValueObjects;

namespace TaskHive.Spaces.Infrastructure.Persistence;

internal sealed class SpaceRoleConverter()
    : ValueConverter<SpaceRole, string>(role => role.Value, value => SpaceRole.Create(value).Value);
