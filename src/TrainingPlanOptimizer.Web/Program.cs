using System.Reflection;
using TrainingPlanOptimizer.Web.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHealthChecks();
builder.Services.AddSingleton<IPlanStore>(_ =>
{
    var dataDirectory = builder.Configuration["DataDirectory"]
        ?? Path.Combine(AppContext.BaseDirectory, "data");
    return new JsonPlanStore(dataDirectory);
});

var app = builder.Build();
var version = Assembly.GetEntryAssembly()?
    .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
    .InformationalVersion ?? "0.1.0";

app.MapGet("/", () => Results.Text($"Training Plan Optimizer v{version}"));

app.MapHealthChecks("/health");

app.Run();
