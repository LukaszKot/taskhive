using TaskHive.Habits.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHealthChecks();
builder.Services.AddHabitsModule(builder.Configuration);

var app = builder.Build();

app.MapHealthChecks("/health");

app.Run();
