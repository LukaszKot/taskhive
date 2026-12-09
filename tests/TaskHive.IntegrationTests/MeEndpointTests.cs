using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace TaskHive.IntegrationTests;

// GET /api/v1/me on the API image, with tokens from a mock OpenID provider
// (ADR-0006).
public class MeEndpointTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    [Fact]
    public async Task Without_a_token_returns_401()
    {
        using var client = fixture.CreateClient();

        var response = await client.GetAsync("/api/v1/me", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task With_a_token_for_another_audience_returns_401()
    {
        var response = await GetMeAsync(await fixture.TokenForAnotherAudienceAsync());

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Without_the_access_as_user_scope_returns_403()
    {
        var response = await GetMeAsync(await fixture.TokenWithoutScopeAsync());

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Returns_the_signed_in_user()
    {
        var response = await GetMeAsync(await fixture.ValidTokenAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var me = await response.Content.ReadFromJsonAsync<Me>(TestContext.Current.CancellationToken);
        Assert.Equal(new Me(ApiFixture.UserId, ApiFixture.UserName, ApiFixture.UserEmail), me);
    }

    // The web app calls the API from its own origin.
    [Fact]
    public async Task Allows_the_web_app_origin()
    {
        using var client = fixture.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/v1/me");
        request.Headers.Add("Origin", ApiFixture.AllowedOrigin);
        request.Headers.Add("Access-Control-Request-Method", "GET");
        request.Headers.Add("Access-Control-Request-Headers", "authorization");

        var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(
            ApiFixture.AllowedOrigin,
            Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
    }

    private async Task<HttpResponseMessage> GetMeAsync(string token)
    {
        using var client = fixture.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        return await client.GetAsync("/api/v1/me", TestContext.Current.CancellationToken);
    }

    private sealed record Me(string Id, string Name, string Email);
}
