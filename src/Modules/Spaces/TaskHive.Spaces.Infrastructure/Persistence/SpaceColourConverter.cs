using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

using TaskHive.Spaces.Domain.ValueObjects;

namespace TaskHive.Spaces.Infrastructure.Persistence;

internal sealed class SpaceColourConverter()
    : ValueConverter<SpaceColour, string>(colour => colour.Value, value => SpaceColour.Create(value).Value);
