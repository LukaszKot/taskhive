using TaskHive.SharedKernel.Results;
using TaskHive.Spaces.Domain.ValueObjects;

namespace TaskHive.Spaces.Application;

internal static class SpaceColours
{
    public static Result<SpaceColour> Parse(string? colour)
    {
        if (colour is null)
        {
            return SpaceColour.Blue;
        }

        if (!Enum.GetNames<SpaceColour>().Contains(colour, StringComparer.Ordinal))
        {
            return Error.Validation($"{colour} is not a space colour.");
        }

        return Enum.Parse<SpaceColour>(colour);
    }
}
