using System.Reflection;
using TrainingPlanOptimizer.Domain;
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
builder.Services.AddSingleton(ExerciseCatalog.Load());

var app = builder.Build();
var version = Assembly.GetEntryAssembly()?
    .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
    .InformationalVersion ?? "0.1.0";

app.Use(async (context, next) =>
{
    try { await next(); }
    catch (ArgumentException exception)
    {
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        await Results.Problem(statusCode: 400, title: "Invalid request", detail: exception.Message)
            .ExecuteAsync(context);
    }
    catch (InvalidDataException exception)
    {
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await Results.Problem(statusCode: 500, title: "Stored plan data is invalid", detail: exception.Message)
            .ExecuteAsync(context);
    }
});

app.UseDefaultFiles();
app.UseStaticFiles();
app.MapGet("/version", () => Results.Ok(new { version }));
app.MapHealthChecks("/health");

var api = app.MapGroup("/api");

api.MapGet("/backup", async (HttpRequest request, IConfiguration configuration,
    IPlanStore store, CancellationToken token) =>
{
    if (!IsAuthorizedBackupRequest(request, configuration)) return Results.Unauthorized();
    return Results.File(await store.ExportAsync(token), "application/json", "training-plan-backup.json");
});

api.MapPut("/backup", async (HttpRequest request, IConfiguration configuration,
    IPlanStore store, CancellationToken token) =>
{
    if (!IsAuthorizedBackupRequest(request, configuration)) return Results.Unauthorized();
    try
    {
        await store.RestoreAsync(request.Body, token);
        return Results.NoContent();
    }
    catch (InvalidDataException exception)
    {
        return Results.BadRequest(Problem($"Backup rejected: {exception.Message}"));
    }
});
api.MapGet("/catalog", (string? search, string? muscleId, ExerciseCatalog catalog) =>
{
    var entries = catalog.Entries.AsEnumerable();
    if (!string.IsNullOrWhiteSpace(search))
        entries = entries.Where(entry => entry.Name.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase));
    if (!string.IsNullOrWhiteSpace(muscleId))
        entries = entries.Where(entry => entry.Exercise.Mapping.Contributions.Any(item =>
            string.Equals(item.MuscleId.Value, muscleId.Trim(), StringComparison.OrdinalIgnoreCase)));
    return Results.Ok(new
    {
        catalog.DatasetVersion,
        catalog.Notice,
        exercises = entries.Select(ToCatalogDto)
    });
});
api.MapGet("/catalog/{exerciseId}", (string exerciseId, ExerciseCatalog catalog) =>
{
    var entry = catalog.FindById(exerciseId);
    return entry is null ? Results.NotFound() : Results.Ok(ToCatalogDto(entry));
});

api.MapGet("/workspace", async (IPlanStore store, ExerciseCatalog catalog, CancellationToken token) =>
{
    var initialPlan = new StoredPlan(Guid.NewGuid().ToString("N"), "My training plan",
        MuscleCatalog.Version, catalog.DatasetVersion,
        [new StoredSession(Guid.NewGuid().ToString("N"), "Session 1", [])], []);
    var plan = await store.GetOrCreateFirstPlanAsync(initialPlan, token);
    return Results.Ok(ToPlanDto(plan));
});

api.MapGet("/plans", async (IPlanStore store, CancellationToken token) =>
    Results.Ok((await store.ListAsync(token)).Select(ToPlanDto)));

api.MapPost("/plans", async (CreatePlanRequest request, IPlanStore store, ExerciseCatalog catalog, CancellationToken token) =>
{
    if (string.IsNullOrWhiteSpace(request.Name))
        return Results.BadRequest(Problem("A plan name is required."));
    var plan = new StoredPlan(Guid.NewGuid().ToString("N"), request.Name.Trim(),
        MuscleCatalog.Version, catalog.DatasetVersion, [], []);
    await store.SaveAsync(plan, token);
    return Results.Created($"/api/plans/{plan.Id}", ToPlanDto(plan));
});

api.MapGet("/plans/{planId}", async (string planId, IPlanStore store, CancellationToken token) =>
{
    var plan = await store.GetAsync(planId, token);
    return plan is null ? Results.NotFound() : Results.Ok(ToPlanDto(plan));
});

api.MapPut("/plans/{planId}", async (string planId, RenameRequest request, IPlanStore store, CancellationToken token) =>
{
    var plan = await store.GetAsync(planId, token);
    if (plan is null) return Results.NotFound();
    if (string.IsNullOrWhiteSpace(request.Name)) return Results.BadRequest(Problem("A plan name is required."));
    var updated = plan with { Name = request.Name.Trim() };
    await store.SaveAsync(updated, token);
    return Results.Ok(ToPlanDto(updated));
});

api.MapDelete("/plans/{planId}", async (string planId, IPlanStore store, CancellationToken token) =>
{
    if (await store.GetAsync(planId, token) is null) return Results.NotFound();
    await store.DeleteAsync(planId, token);
    return Results.NoContent();
});

api.MapPost("/plans/{planId}/sessions", async (string planId, CreateSessionRequest request, IPlanStore store, CancellationToken token) =>
{
    var plan = await store.GetAsync(planId, token);
    if (plan is null) return Results.NotFound();
    if (string.IsNullOrWhiteSpace(request.Name)) return Results.BadRequest(Problem("A session name is required."));
    var session = new StoredSession(Guid.NewGuid().ToString("N"), request.Name.Trim(), []);
    var updated = plan with { Sessions = plan.Sessions.Append(session).ToArray() };
    await store.SaveAsync(updated, token);
    return Results.Created($"/api/plans/{planId}/sessions/{session.Id}", session);
});

api.MapPut("/plans/{planId}/sessions/order", async (string planId, SessionOrderRequest request, IPlanStore store, CancellationToken token) =>
{
    var plan = await store.GetAsync(planId, token);
    if (plan is null) return Results.NotFound();
    var ids = request.SessionIds ?? [];
    if (ids.Length != plan.Sessions.Count || ids.Distinct(StringComparer.Ordinal).Count() != ids.Length ||
        !ids.ToHashSet(StringComparer.Ordinal).SetEquals(plan.Sessions.Select(session => session.Id)))
        return Results.BadRequest(Problem("SessionIds must contain every session identifier exactly once."));
    var byId = plan.Sessions.ToDictionary(session => session.Id, StringComparer.Ordinal);
    var updated = plan with { Sessions = ids.Select(id => byId[id]).ToArray() };
    await store.SaveAsync(updated, token);
    return Results.Ok(ToPlanDto(updated));
});

api.MapPut("/plans/{planId}/sessions/{sessionId}", async (string planId, string sessionId, RenameRequest request, IPlanStore store, CancellationToken token) =>
{
    var plan = await store.GetAsync(planId, token);
    if (plan is null) return Results.NotFound();
    if (string.IsNullOrWhiteSpace(request.Name)) return Results.BadRequest(Problem("A session name is required."));
    var index = plan.Sessions.ToList().FindIndex(session => session.Id == sessionId);
    if (index < 0) return Results.NotFound();
    var sessions = plan.Sessions.ToArray();
    sessions[index] = sessions[index] with { Name = request.Name.Trim() };
    var updated = plan with { Sessions = sessions };
    await store.SaveAsync(updated, token);
    return Results.Ok(sessions[index]);
});

api.MapDelete("/plans/{planId}/sessions/{sessionId}", async (string planId, string sessionId, IPlanStore store, CancellationToken token) =>
{
    var plan = await store.GetAsync(planId, token);
    if (plan is null) return Results.NotFound();
    if (!plan.Sessions.Any(session => session.Id == sessionId)) return Results.NotFound();
    var updated = plan with { Sessions = plan.Sessions.Where(session => session.Id != sessionId).ToArray() };
    await store.SaveAsync(updated, token);
    return Results.NoContent();
});

api.MapPost("/plans/{planId}/sessions/{sessionId}/exercises/{exerciseId}", async (
    string planId, string sessionId, string exerciseId, IPlanStore store, ExerciseCatalog catalog, CancellationToken token) =>
{
    var plan = await store.GetAsync(planId, token);
    if (plan is null) return Results.NotFound();
    var sessionIndex = plan.Sessions.ToList().FindIndex(session => session.Id == sessionId);
    if (sessionIndex < 0) return Results.NotFound();
    var entry = catalog.FindById(exerciseId);
    if (entry is null) return Results.NotFound(Problem($"Exercise '{exerciseId}' is not in the catalog."));
    var session = plan.Sessions[sessionIndex];
    if (session.Exercises.Any(item => string.Equals(item.Id, entry.Id, StringComparison.OrdinalIgnoreCase)))
        return Results.Conflict(Problem($"Exercise '{entry.Id}' is already in this session."));
    var updatedSession = session with
    {
        Exercises = session.Exercises.Append(new StoredExerciseSelection(entry.Id, entry.Name, entry.Exercise.Mapping.Revision)).ToArray()
    };
    var sessions = plan.Sessions.ToArray();
    sessions[sessionIndex] = updatedSession;
    await store.SaveAsync(plan with { Sessions = sessions }, token);
    return Results.Ok(ToSessionDto(updatedSession));
});

api.MapDelete("/plans/{planId}/sessions/{sessionId}/exercises/{exerciseId}", async (
    string planId, string sessionId, string exerciseId, IPlanStore store, CancellationToken token) =>
{
    var plan = await store.GetAsync(planId, token);
    if (plan is null) return Results.NotFound();
    var sessionIndex = plan.Sessions.ToList().FindIndex(session => session.Id == sessionId);
    if (sessionIndex < 0) return Results.NotFound();
    var session = plan.Sessions[sessionIndex];
    if (!session.Exercises.Any(item => string.Equals(item.Id, exerciseId, StringComparison.OrdinalIgnoreCase)))
        return Results.NotFound();
    var sessions = plan.Sessions.ToArray();
    sessions[sessionIndex] = session with
    {
        Exercises = session.Exercises.Where(item => !string.Equals(item.Id, exerciseId, StringComparison.OrdinalIgnoreCase)).ToArray()
    };
    await store.SaveAsync(plan with { Sessions = sessions }, token);
    return Results.NoContent();
});

api.MapGet("/plans/{planId}/sessions/{sessionId}/coverage", async (
    string planId, string sessionId, IPlanStore store, ExerciseCatalog catalog, CancellationToken token) =>
{
    var plan = await store.GetAsync(planId, token);
    if (plan is null) return Results.NotFound();
    var session = plan.Sessions.SingleOrDefault(item => item.Id == sessionId);
    if (session is null) return Results.NotFound();
    var result = CoverageCalculator.Calculate(ToDomainSession(plan, session, catalog));
    return Results.Ok(new
    {
        result.SessionId, result.SessionName,
        muscles = result.Muscles.Select(item => new
        {
            muscleId = item.Muscle.Id.Value, item.Muscle.Name, item.Muscle.Group,
            item.Coverage, item.RemainingGap, status = item.Status.ToString()
        }),
        result.UnmappedExerciseIds
    });
});

api.MapGet("/plans/{planId}/sessions/{sessionId}/recommendations", async (
    string planId, string sessionId, IPlanStore store, ExerciseCatalog catalog, CancellationToken token) =>
{
    var plan = await store.GetAsync(planId, token);
    if (plan is null) return Results.NotFound();
    var session = plan.Sessions.SingleOrDefault(item => item.Id == sessionId);
    if (session is null) return Results.NotFound();
    var domainSession = ToDomainSession(plan, session, catalog);
    var coverage = CoverageCalculator.Calculate(domainSession);
    var result = ExerciseRecommendationEngine.Recommend(domainSession, coverage, catalog.Entries);
    return Results.Ok(new
    {
        result.SessionId, result.SessionName,
        recommendations = result.Recommendations.Select(item => new
        {
            item.Rank, exercise = ToCatalogDto(item.Candidate), item.MarginalCoverageGain,
            contributions = item.Contributions.Select(contribution => new
            {
                muscleId = contribution.Muscle.Id.Value, contribution.Muscle.Name,
                contribution.EstimatedContribution, contribution.RemainingGapBefore, contribution.RemainingGapAfter
            })
        })
    });
});

app.Run();

static bool IsAuthorizedBackupRequest(HttpRequest request, IConfiguration configuration)
{
    var expected = configuration["BackupKey"];
    var authorization = request.Headers["Authorization"].ToString();
    if (string.IsNullOrWhiteSpace(expected) ||
        !authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        return false;

    var expectedBytes = System.Text.Encoding.UTF8.GetBytes(expected);
    var suppliedBytes = System.Text.Encoding.UTF8.GetBytes(authorization["Bearer ".Length..]);
    return expectedBytes.Length == suppliedBytes.Length &&
        System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(expectedBytes, suppliedBytes);
}

static object Problem(string detail) => new { title = "Invalid request", detail };
static object ToPlanDto(StoredPlan plan) => new
{
    plan.Id, plan.Name, plan.MuscleTaxonomyRevision, plan.ExerciseCatalogRevision,
    sessions = plan.Sessions.Select(ToSessionDto)
};
static object ToSessionDto(StoredSession session) => new
{
    session.Id, session.Name,
    exercises = session.Exercises.Select(exercise => new { exercise.Id, exercise.Name, exercise.MappingRevision })
};
static object ToCatalogDto(ExerciseCatalogEntry entry) => new
{
    entry.Id, entry.Name, entry.MovementVariant, entry.Rationale, entry.Provenance,
    entry.Reviewer, entry.RevisionDate, entry.ReviewStatus,
    mapping = new
    {
        source = entry.Exercise.Mapping.Source.ToString(),
        entry.Exercise.Mapping.Revision,
        isMapped = entry.Exercise.IsMapped,
        contributions = entry.Exercise.Mapping.Contributions.Select(item => new { muscleId = item.MuscleId.Value, item.Value })
    }
};

static TrainingSession ToDomainSession(StoredPlan plan, StoredSession session, ExerciseCatalog catalog)
{
    var overrides = plan.MappingOverrides.ToDictionary(item => item.ExerciseId, StringComparer.OrdinalIgnoreCase);
    var exercises = session.Exercises.Select(selection =>
    {
        var entry = catalog.FindById(selection.Id);
        if (overrides.TryGetValue(selection.Id, out var mappingOverride))
        {
            var contributions = mappingOverride.Contributions.Select(item =>
                new MuscleContribution(new MuscleId(item.MuscleId), item.Value));
            return new Exercise(selection.Id, selection.Name,
                new ExerciseMapping(MappingSource.UserOverride, contributions));
        }
        if (entry is not null) return entry.Exercise;
        return new Exercise(selection.Id, selection.Name, ExerciseMapping.Unmapped());
    });
    return new TrainingSession(session.Id, session.Name, exercises);
}

public sealed record CreatePlanRequest(string Name);
public sealed record CreateSessionRequest(string Name);
public sealed record RenameRequest(string Name);
public sealed record SessionOrderRequest(string[] SessionIds);

public partial class Program { }
