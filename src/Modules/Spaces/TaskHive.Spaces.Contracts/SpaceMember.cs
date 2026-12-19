namespace TaskHive.Spaces.Contracts;

public sealed record SpaceMember(Guid Id, string? Name, string? Email, string Role, DateTimeOffset JoinedAt, bool IsYou);
