namespace TaskHive.Spaces.Contracts;

public sealed record MySpace(Guid Id, string Name, string Role, string? Emoji, string Colour, Guid MemberId);
