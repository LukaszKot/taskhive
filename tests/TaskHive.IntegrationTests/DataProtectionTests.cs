using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using TaskHive.Api;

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

    [Fact]
    public void Keys_persist_to_blob_storage_wrapped_by_the_key_vault_key()
    {
        var options = KeyManagementOptionsFor(FullSettings());

        Assert.Equal("AzureBlobXmlRepository", options.XmlRepository?.GetType().Name);
        Assert.Equal("AzureKeyVaultXmlEncryptor", options.XmlEncryptor?.GetType().Name);
    }

    [Theory]
    [InlineData("DataProtection:KeyIdentifier")]
    [InlineData("AZURE_CLIENT_ID")]
    public void Persisting_keys_without_a_required_setting_fails(string missingSetting)
    {
        var settings = FullSettings();
        settings.Remove(missingSetting);

        var exception = Assert.Throws<InvalidOperationException>(() => KeyManagementOptionsFor(settings));

        Assert.Contains(missingSetting, exception.Message);
    }

    [Fact]
    public void Without_a_blob_uri_no_key_repository_is_configured()
    {
        var options = KeyManagementOptionsFor([]);

        Assert.Null(options.XmlRepository);
        Assert.Null(options.XmlEncryptor);
    }

    private static Dictionary<string, string?> FullSettings() => new()
    {
        ["DataProtection:BlobUri"] = "https://example.blob.core.windows.net/data-protection/keys.xml",
        ["DataProtection:KeyIdentifier"] = "https://example.vault.azure.net/keys/data-protection",
        ["AZURE_CLIENT_ID"] = Guid.NewGuid().ToString(),
    };

    private static KeyManagementOptions KeyManagementOptionsFor(Dictionary<string, string?> settings)
    {
        using var provider = new ServiceCollection()
            .AddTaskHiveDataProtection(new ConfigurationBuilder().AddInMemoryCollection(settings).Build())
            .BuildServiceProvider();

        return provider.GetRequiredService<IOptions<KeyManagementOptions>>().Value;
    }
}
