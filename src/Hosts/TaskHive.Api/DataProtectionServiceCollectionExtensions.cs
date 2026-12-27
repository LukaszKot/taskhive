using Microsoft.AspNetCore.DataProtection;

namespace TaskHive.Api;

public static class DataProtectionServiceCollectionExtensions
{
    public static IServiceCollection AddTaskHiveDataProtection(
        this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDataProtection().SetApplicationName("TaskHive");

        return services;
    }
}
