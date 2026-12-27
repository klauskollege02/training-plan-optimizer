using TrainingPlanOptimizer.Domain;
using TrainingPlanOptimizer.Persistence;
using Xunit;

namespace TrainingPlanOptimizer.Domain.Tests;

public sealed class JsonTrainingPlanStoreTests
{
    [Fact]
    public async Task SaveAndReload_PreservesPlanSessionsExercisesAndSeparateOverrides()
    {
        var path = NewStorePath();
        try
        {
            var curated = CreateExercise("bench-press", MappingSource.CuratedDefault, "0.1.0", "upper-chest", 0.55m);
            var userOverride = CreateExercise("bench-press", MappingSource.UserOverride, null, "upper-chest", 0.8m);
            var plan = new TrainingPlan("plan-1", "Hypertrophy", [
                new TrainingSession("push", "Push", [curated]),
                new TrainingSession("pull", "Pull", [CreateExercise("row", MappingSource.CuratedDefault, "0.1.0", "lats", 0.7m)])
            ]);
            var store = new JsonTrainingPlanStore(path);

            await store.SaveAsync(new TrainingPlanStoreSnapshot(plan, [userOverride]));
            await store.SaveAsync(new TrainingPlanStoreSnapshot(
                new TrainingPlan(plan.Id, "Hypertrophy updated", plan.Sessions), [userOverride]));
            var loaded = await new JsonTrainingPlanStore(path).LoadAsync();

            Assert.NotNull(loaded.Plan);
            Assert.Equal("Hypertrophy updated", loaded.Plan.Name);
            Assert.Equal(new[] { "push", "pull" }, loaded.Plan.Sessions.Select(session => session.Id));
            Assert.Equal("bench-press", loaded.Plan.Sessions[0].Exercises[0].Id);
            Assert.Equal("0.1.0", loaded.Plan.Sessions[0].Exercises[0].Mapping.Revision);
            Assert.Equal(MappingSource.CuratedDefault, loaded.Plan.Sessions[0].Exercises[0].Mapping.Source);
            Assert.Single(loaded.MappingOverrides);
            Assert.Equal("bench-press", loaded.MappingOverrides[0].Id);
            Assert.Equal(MappingSource.UserOverride, loaded.MappingOverrides[0].Mapping.Source);
            Assert.Equal(0.8m, loaded.MappingOverrides[0].Mapping.Contributions[0].Value);
        }
        finally
        {
            DeleteStoreDirectory(path);
        }
    }

    [Fact]
    public async Task LoadAsync_InitializesAnEmptyStoreWithoutInventingAPlan()
    {
        var path = NewStorePath();
        try
        {
            var loaded = await new JsonTrainingPlanStore(path).LoadAsync();

            Assert.Null(loaded.Plan);
            Assert.Empty(loaded.MappingOverrides);
            Assert.False(File.Exists(path));
        }
        finally
        {
            DeleteStoreDirectory(path);
        }
    }

    [Fact]
    public async Task LoadAsync_MigratesVersionZeroPlanOnlyDocument()
    {
        var path = NewStorePath();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllTextAsync(path, """
                {
                  "plan": {
                    "id": "plan-legacy",
                    "name": "Legacy plan",
                    "sessions": [{
                      "id": "day-a",
                      "name": "Day A",
                      "exercises": [{
                        "id": "squat",
                        "name": "Squat",
                        "source": "CuratedDefault",
                        "revision": "0.1.0",
                        "contributions": [{ "muscleId": "quadriceps", "value": 0.6 }]
                      }]
                    }]
                  }
                }
                """);

            var loaded = await new JsonTrainingPlanStore(path).LoadAsync();
            var migratedJson = await File.ReadAllTextAsync(path);

            Assert.Equal("plan-legacy", loaded.Plan?.Id);
            Assert.Empty(loaded.MappingOverrides);
            Assert.Contains("\"schemaVersion\": 1", migratedJson);
            Assert.Contains("\"mappingOverrides\": []", migratedJson);
        }
        finally
        {
            DeleteStoreDirectory(path);
        }
    }

    [Fact]
    public async Task SaveAsync_RejectsCuratedEntriesInTheUserOverrideCollection()
    {
        var path = NewStorePath();
        var curated = CreateExercise("bench", MappingSource.CuratedDefault, "0.1.0", "upper-chest", 0.5m);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            new JsonTrainingPlanStore(path).SaveAsync(new TrainingPlanStoreSnapshot(null, [curated])));
        DeleteStoreDirectory(path);
    }

    [Fact]
    public void TrainingSession_RejectsDuplicateExerciseSelections()
    {
        var exercise = CreateExercise("bench", MappingSource.CuratedDefault, "0.1.0", "upper-chest", 0.5m);

        Assert.Throws<ArgumentException>(() =>
            new TrainingSession("push", "Push", [exercise, exercise]));
    }

    private static Exercise CreateExercise(
        string id,
        MappingSource source,
        string? revision,
        string muscleId,
        decimal value)
        => new(id, id, new ExerciseMapping(source, [
            new MuscleContribution(new MuscleId(muscleId), value)
        ], revision));

    private static string NewStorePath()
        => Path.Combine(Path.GetTempPath(), "training-plan-optimizer-tests", Guid.NewGuid().ToString("N"), "plan.json");

    private static void DeleteStoreDirectory(string path)
    {
        var directory = Path.GetDirectoryName(path);
        if (directory is not null && Directory.Exists(directory))
            Directory.Delete(directory, recursive: true);
    }
}
