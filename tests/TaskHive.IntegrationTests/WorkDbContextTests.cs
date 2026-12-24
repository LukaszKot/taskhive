using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using TaskHive.Work.Infrastructure.Persistence;

namespace TaskHive.IntegrationTests;

public class WorkDbContextTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    // A model change without a migration would never reach the database.
    [Fact]
    public void Model_has_no_pending_changes()
    {
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<WorkDbContext>();

        Assert.False(context.Database.HasPendingModelChanges());
    }
}
