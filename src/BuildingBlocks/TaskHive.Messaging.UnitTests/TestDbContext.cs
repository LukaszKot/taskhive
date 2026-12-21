using Microsoft.EntityFrameworkCore;

using TaskHive.Persistence;
using TaskHive.SharedKernel;

namespace TaskHive.Messaging.UnitTests;

public sealed class TestDbContext(DbContextOptions<TestDbContext> options, SpaceContext spaceContext)
    : SpaceScopedDbContext(options, spaceContext);
