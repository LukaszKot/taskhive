using System.Security.Claims;

using Mediator;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;

using TaskHive.Api;
using TaskHive.Habits.Infrastructure;
using TaskHive.Messaging;
using TaskHive.SharedKernel;
using TaskHive.Spaces.Application.Commands;
using TaskHive.Spaces.Contracts;
using TaskHive.Spaces.Infrastructure;
using TaskHive.Sync;
using TaskHive.Work.Infrastructure;

const string ApiUserPolicy = "ApiUser";

var builder = WebApplication.CreateBuilder(args);
builder.Configuration["ConnectionStrings:TaskHive"] =
    SqlConnectionDefaults.WithMinimumConnectTimeout(builder.Configuration.GetConnectionString("TaskHive"));

// Keys stay in memory until PA-105 persists them to Blob Storage.
builder.Services.AddDataProtection().SetApplicationName("TaskHive");
builder.Services.AddControllers();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<UniqueConstraintConflictHandler>();
builder.Services.AddHealthChecks();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<SpaceContext>();
builder.Services.AddHabitsModule(builder.Configuration);
builder.Services.AddSpacesModule(builder.Configuration);
builder.Services.AddWorkModule(builder.Configuration);
builder.Services.AddSync();
builder.Services.AddMessaging(builder.Configuration);
builder.Services.AddMediator((MediatorOptions options) =>
{
    options.ServiceLifetime = ServiceLifetime.Scoped;
    options.Assemblies = [typeof(OnboardCommand), typeof(OnboardHandler), typeof(PullChangesQuery)];
    options.PipelineBehaviors = [typeof(UnitOfWorkBehavior<,>)];
});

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

app.UseExceptionHandler();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health");

app.MapControllers().RequireAuthorization(ApiUserPolicy);

app.Run();
