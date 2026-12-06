using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace TaskHive.IntegrationTests;

public class DataProtectionTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    // Replicas share keys only if they share the application name; the
    // default is the content root path, which can differ between images.
    [Fact]
    public void Application_name_is_TaskHive()
    {
        var options = factory.Services.GetRequiredService<IOptions<DataProtectionOptions>>().Value;

        Assert.Equal("TaskHive", options.ApplicationDiscriminator);
    }
}
