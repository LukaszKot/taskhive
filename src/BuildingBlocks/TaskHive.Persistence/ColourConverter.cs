using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

using TaskHive.SharedKernel.ValueObjects;

namespace TaskHive.Persistence;

public sealed class ColourConverter()
    : ValueConverter<Colour, string>(colour => colour.Value, value => Colour.Create(value).Value);
