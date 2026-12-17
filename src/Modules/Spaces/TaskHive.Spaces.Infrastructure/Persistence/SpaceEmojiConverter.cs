using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

using TaskHive.Spaces.Domain.ValueObjects;

namespace TaskHive.Spaces.Infrastructure.Persistence;

internal sealed class SpaceEmojiConverter()
    : ValueConverter<SpaceEmoji, string>(emoji => emoji.Value, value => SpaceEmoji.Create(value).Value!);
