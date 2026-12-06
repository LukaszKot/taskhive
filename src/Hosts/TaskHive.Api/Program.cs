using Microsoft.AspNetCore.DataProtection;

using TaskHive.Api;
using TaskHive.Habits.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// Keys stay in memory until PA-105 persists them to Blob Storage.
builder.Services.AddDataProtection().SetApplicationName("TaskHive");
builder.Services.AddHealthChecks();
builder.Services.AddHabitsModule(builder.Configuration);

var app = builder.Build();

// The migrate job runs the same image with this argument (ADR-0004). An
// exception exits non-zero, which fails the job and stops the deploy.
if (args is ["migrate"])
{
    await DatabaseMigrator.MigrateAsync(app.Services);
    return;
}

app.MapHealthChecks("/health");

app.Run();
