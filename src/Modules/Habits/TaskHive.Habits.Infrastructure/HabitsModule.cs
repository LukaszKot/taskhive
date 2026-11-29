using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace TaskHive.Habits.Infrastructure;

public static class HabitsModule
{
    public static IServiceCollection AddHabitsModule(this IServiceCollection services, IConfiguration configuration) =>
        services;
}
