using System.Security.Claims;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;

using TaskHive.Api;
using TaskHive.Habits.Infrastructure;
using TaskHive.SharedKernel;
using TaskHive.Spaces.Contracts;
using TaskHive.Spaces.Infrastructure;

const string ApiUserPolicy = "ApiUser";

var builder = WebApplication.CreateBuilder(args);
builder.Configuration["ConnectionStrings:TaskHive"] =
    SqlConnectionDefaults.WithMinimumConnectTimeout(builder.Configuration.GetConnectionString("TaskHive"));

// Keys stay in memory until PA-105 persists them to Blob Storage.
builder.Services.AddDataProtection().SetApplicationName("TaskHive");
builder.Services.AddHealthChecks();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<SpaceContext>();
builder.Services.AddScoped<SpaceMembershipFilter>();
builder.Services.AddHabitsModule(builder.Configuration);
builder.Services.AddSpacesModule(builder.Configuration);

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        builder.Configuration.Bind("Authentication", options);
        options.MapInboundClaims = false;
    });
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(ApiUserPolicy, policy => policy
        .RequireAuthenticatedUser()
        .RequireAssertion(context =>
            context.User.FindFirstValue("scp")?.Split(' ').Contains("access_as_user") == true));
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy
    .WithOrigins(builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [])
    .AllowAnyHeader()
    .AllowAnyMethod()));

var app = builder.Build();

// The migrate job runs the same image with this argument (ADR-0004). An
// exception exits non-zero, which fails the job and stops the deploy.
if (args is ["migrate"])
{
    await DatabaseMigrator.MigrateAsync(app.Services);
    return;
}

app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health");

var api = app.MapGroup("/api/v1").RequireAuthorization(ApiUserPolicy);
api.MapGet("/me", MeAsync);
api.MapPost("/me", async (ClaimsPrincipal user, ISpaces spaces, CancellationToken cancellationToken) =>
{
    await spaces.OnboardAsync(
        user.FindFirstValue("oid")!, user.FindFirstValue("name"), user.FindFirstValue("email"), cancellationToken);

    return await MeAsync(user, spaces, cancellationToken);
});

var space = api.MapGroup("/spaces/{spaceId:guid}").AddEndpointFilter<SpaceMembershipFilter>();
space.MapGet("/", async (Guid spaceId, ClaimsPrincipal user, ISpaces spaces, CancellationToken cancellationToken) =>
    await spaces.FindMySpaceAsync(user.FindFirstValue("oid")!, spaceId, cancellationToken));

app.Run();

static async Task<Me> MeAsync(ClaimsPrincipal user, ISpaces spaces, CancellationToken cancellationToken)
{
    var oid = user.FindFirstValue("oid")!;

    return new Me(
        oid,
        user.FindFirstValue("name"),
        user.FindFirstValue("email"),
        await spaces.GetMySpacesAsync(oid, cancellationToken));
}

internal sealed record Me(string Id, string? Name, string? Email, IReadOnlyList<MySpace> Spaces);
