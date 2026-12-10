using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

using TaskHive.SharedKernel.ValueObjects;

namespace TaskHive.Persistence;

public sealed class SpaceIdConverter() : ValueConverter<SpaceId, Guid>(id => id.Value, value => new SpaceId(value));
