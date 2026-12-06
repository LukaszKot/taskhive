using Microsoft.EntityFrameworkCore;

namespace TaskHive.Habits.Infrastructure.Persistence;

public sealed class HabitsDbContext(DbContextOptions<HabitsDbContext> options) : DbContext(options)
{
    public const string Schema = "habits";
}
