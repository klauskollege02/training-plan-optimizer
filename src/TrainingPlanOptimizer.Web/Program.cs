using System.Reflection;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHealthChecks();

var app = builder.Build();
var version = Assembly.GetEntryAssembly()?
    .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
    .InformationalVersion ?? "0.1.0";

app.MapGet("/", () => Results.Text($"Training Plan Optimizer v{version}"));

app.MapHealthChecks("/health");

app.Run();
