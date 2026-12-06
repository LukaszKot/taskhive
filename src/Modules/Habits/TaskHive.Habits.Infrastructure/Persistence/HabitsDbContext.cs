using Microsoft.EntityFrameworkCore;

namespace TaskHive.Habits.Infrastructure.Persistence;

// Each module owns a DbContext, a schema and its own migrations history table.
public sealed class HabitsDbContext(DbContextOptions<HabitsDbContext> options) : DbContext(options)
{
    public const string Schema = "habits";

    protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.HasDefaultSchema(Schema);
}
