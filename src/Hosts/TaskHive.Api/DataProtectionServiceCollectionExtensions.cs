using Azure.Identity;

using Microsoft.AspNetCore.DataProtection;

namespace TaskHive.Api;

public static class DataProtectionServiceCollectionExtensions
{
    public static IServiceCollection AddTaskHiveDataProtection(
        this IServiceCollection services, IConfiguration configuration)
    {
        var builder = services.AddDataProtection().SetApplicationName("TaskHive");

        var blobUri = configuration["DataProtection:BlobUri"];
        if (string.IsNullOrEmpty(blobUri))
        {
            return services;
        }

        var keyIdentifier = configuration["DataProtection:KeyIdentifier"]
            ?? throw new InvalidOperationException("DataProtection:KeyIdentifier is not set.");
        var clientId = configuration["AZURE_CLIENT_ID"]
            ?? throw new InvalidOperationException("AZURE_CLIENT_ID is not set.");
        var credential = new ManagedIdentityCredential(ManagedIdentityId.FromUserAssignedClientId(clientId));

        builder
            .PersistKeysToAzureBlobStorage(new Uri(blobUri), credential)
            .ProtectKeysWithAzureKeyVault(new Uri(keyIdentifier), credential);

        return services;
    }
}
