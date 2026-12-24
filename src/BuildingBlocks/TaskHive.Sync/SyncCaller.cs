using TaskHive.SharedKernel.ValueObjects;

namespace TaskHive.Sync;

public readonly record struct SyncCaller(SpaceId SpaceId, UserProfileId MemberId);
