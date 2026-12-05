using Microsoft.AspNetCore.DataProtection;

using TaskHive.Habits.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// Keys stay in memory until PA-105 persists them to Blob Storage.
builder.Services.AddDataProtection().SetApplicationName("TaskHive");
builder.Services.AddHealthChecks();
builder.Services.AddHabitsModule(builder.Configuration);

var app = builder.Build();

app.MapHealthChecks("/health");

app.Run();
