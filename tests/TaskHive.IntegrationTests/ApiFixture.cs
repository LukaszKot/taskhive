using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using DotNet.Testcontainers.Images;
using DotNet.Testcontainers.Networks;

namespace TaskHive.IntegrationTests;

// The API image with a mock OpenID provider in place of the External ID
// tenant (ADR-0006), on one Docker network. The provider issues a token per
// kind below, picked by the `scope` the test asks for.
public sealed class ApiFixture : IAsyncLifetime
{
    public const string Audience = "api://taskhive-test";
    public const string AllowedOrigin = "https://web.example.test";
    public const string UserId = "00000000-0000-0000-0000-0000000000a1";
    public const string UserName = "Ada Lovelace";
    public const string UserEmail = "ada@example.test";

    private const string IssuerAlias = "issuer";
    private const int IssuerPort = 8080;
    private const int ApiPort = 8080;

    private readonly INetwork network;
    private readonly IFutureDockerImage apiImage;
    private readonly IContainer issuer;
    private readonly IContainer api;

    public ApiFixture()
    {
        network = new NetworkBuilder().Build();
        issuer = new ContainerBuilder("ghcr.io/navikt/mock-oauth2-server:8.0.1")
            .WithNetwork(network)
            .WithNetworkAliases(IssuerAlias)
            .WithPortBinding(IssuerPort, true)
            .WithEnvironment("JSON_CONFIG", IssuerConfig())
            .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(r =>
                r.ForPort(IssuerPort).ForPath("/default/.well-known/openid-configuration")))
            .Build();
        apiImage = new ImageFromDockerfileBuilder()
            .WithDockerfileDirectory(CommonDirectoryPath.GetGitDirectory(), string.Empty)
            .WithDockerfile("src/Hosts/TaskHive.Api/Dockerfile")
            .Build();
        api = new ContainerBuilder(apiImage)
            .WithNetwork(network)
            .WithPortBinding(ApiPort, true)
            .WithEnvironment("Authentication__Authority", $"http://{IssuerAlias}:{IssuerPort}/default")
            .WithEnvironment("Authentication__Audience", Audience)
            .WithEnvironment("Authentication__RequireHttpsMetadata", "false")
            .WithEnvironment("Cors__AllowedOrigins__0", AllowedOrigin)
            .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(r =>
                r.ForPort(ApiPort).ForPath("/health")))
            .Build();
    }

    public HttpClient CreateClient() =>
        new() { BaseAddress = new Uri($"http://{api.Hostname}:{api.GetMappedPublicPort(ApiPort)}") };

    public Task<string> ValidTokenAsync() => TokenAsync(TokenKind.Valid);

    public Task<string> TokenWithoutScopeAsync() => TokenAsync(TokenKind.WithoutScope);

    public Task<string> TokenForAnotherAudienceAsync() => TokenAsync(TokenKind.AnotherAudience);

    public async ValueTask InitializeAsync()
    {
        await network.CreateAsync();
        await Task.WhenAll(issuer.StartAsync(), apiImage.CreateAsync());
        await api.StartAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await api.DisposeAsync();
        await issuer.DisposeAsync();
        await apiImage.DisposeAsync();
        await network.DisposeAsync();
    }

    // The provider names the issuer after the Host header, so tokens fetched
    // through the mapped port must claim the address the API sees.
    private async Task<string> TokenAsync(string kind)
    {
        using var http = new HttpClient();
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"http://{issuer.Hostname}:{issuer.GetMappedPublicPort(IssuerPort)}/default/token")
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "client_credentials",
                ["client_id"] = "test-client",
                ["client_secret"] = "test-secret",
                ["scope"] = kind,
            }),
        };
        request.Headers.Host = $"{IssuerAlias}:{IssuerPort}";

        using var response = await http.SendAsync(request, TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
        var token = await response.Content.ReadFromJsonAsync<TokenResponse>(TestContext.Current.CancellationToken);

        return token!.AccessToken;
    }

    private static string IssuerConfig()
    {
        var user = new Dictionary<string, object>
        {
            ["sub"] = UserId,
            ["oid"] = UserId,
            ["name"] = UserName,
            ["email"] = UserEmail,
        };

        object Mapping(string kind, string audience, string? scope) => new
        {
            requestParam = "scope",
            match = kind,
            claims = scope is null
                ? new Dictionary<string, object>(user) { ["aud"] = new[] { audience } }
                : new Dictionary<string, object>(user) { ["aud"] = new[] { audience }, ["scp"] = scope },
        };

        return JsonSerializer.Serialize(new
        {
            interactiveLogin = false,
            tokenCallbacks = new[]
            {
                new
                {
                    issuerId = "default",
                    tokenExpiry = 3600,
                    requestMappings = new[]
                    {
                        Mapping(TokenKind.Valid, Audience, "access_as_user"),
                        Mapping(TokenKind.WithoutScope, Audience, null),
                        Mapping(TokenKind.AnotherAudience, "api://another-app", "access_as_user"),
                    },
                },
            },
        });
    }

    private static class TokenKind
    {
        public const string Valid = "valid";
        public const string WithoutScope = "without-scope";
        public const string AnotherAudience = "another-audience";
    }

    private sealed record TokenResponse([property: JsonPropertyName("access_token")] string AccessToken);
}
