using TaskHive.Habits.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHabitsModule(builder.Configuration);

var app = builder.Build();

app.Run();
