using Microsoft.Data.SqlClient;

namespace TaskHive.IntegrationTests;

public class SqlAuthenticationTests
{
    // The API and the migrate job connect with Authentication=Active Directory
    // Managed Identity. Since SqlClient 7 its provider is a separate package,
    // and without it connections fail only at runtime, in Azure.
    [Fact]
    public void Managed_identity_authentication_is_available() =>
        Assert.NotNull(SqlAuthenticationProvider.GetProvider(SqlAuthenticationMethod.ActiveDirectoryManagedIdentity));
}
