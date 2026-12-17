using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

using TaskHive.Spaces.Domain.ValueObjects;

namespace TaskHive.Spaces.Infrastructure.Persistence;

internal sealed class SpaceNameConverter()
    : ValueConverter<SpaceName, string>(name => name.Value, value => SpaceName.Create(value).Value);
