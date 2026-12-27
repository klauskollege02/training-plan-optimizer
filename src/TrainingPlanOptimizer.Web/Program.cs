using System.Reflection;
using TrainingPlanOptimizer.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHealthChecks();
builder.Services.AddSingleton(_ => new JsonTrainingPlanStore(
    builder.Configuration["TRAINING_PLAN_DATA_PATH"] ?? "/data/training-plan.json"));

var app = builder.Build();
var version = Assembly.GetEntryAssembly()?
    .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
    .InformationalVersion ?? "0.1.0";

app.MapGet("/", () => Results.Text($"Training Plan Optimizer v{version}"));

app.MapHealthChecks("/health");

app.Run();
