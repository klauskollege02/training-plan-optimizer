using System.Reflection;
using TrainingPlanOptimizer.Web.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHealthChecks();
builder.Services.AddSingleton<IPlanStore>(_ =>
{
    var localDataRoot = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    var defaultDataDirectory = string.IsNullOrWhiteSpace(localDataRoot)
        ? Path.Combine(Path.GetTempPath(), "training-plan-optimizer")
        : Path.Combine(localDataRoot, "TrainingPlanOptimizer");
    var dataDirectory = builder.Configuration["DataDirectory"] ?? defaultDataDirectory;
    return new JsonPlanStore(dataDirectory);
});

var app = builder.Build();
var version = Assembly.GetEntryAssembly()?
    .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
    .InformationalVersion ?? "0.1.0";

app.MapGet("/", () => Results.Text($"Training Plan Optimizer v{version}"));

app.MapHealthChecks("/health");

app.Run();
