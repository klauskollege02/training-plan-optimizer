var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHealthChecks();

var app = builder.Build();

app.MapGet("/", () => Results.Ok(new
{
    application = "Training Plan Optimizer",
    status = "sample",
    message = "The container is running. The application stays on your home network."
}));

app.MapHealthChecks("/health");

app.Run();
