using Xunit;
using System.Text.Json;
using TrainingPlanOptimizer.Web.Persistence;

namespace TrainingPlanOptimizer.Domain.Tests;

public sealed class JsonPlanStoreTests
{
    [Fact]
    public async Task SavesAndReloadsPlanAcrossStoreInstances()
    {
        var directory = CreateDirectory();
        try
        {
            var plan = CreatePlan();
            await new JsonPlanStore(directory).SaveAsync(plan);

            var loaded = await new JsonPlanStore(directory).GetAsync(plan.Id);

            Assert.Equal(plan.Id, loaded!.Id);
            Assert.Equal(plan.Name, loaded.Name);
            Assert.Equal(plan.MuscleTaxonomyRevision, loaded.MuscleTaxonomyRevision);
            Assert.Equal(plan.ExerciseCatalogRevision, loaded.ExerciseCatalogRevision);
            Assert.Equal(plan.Sessions.Select(x => x.Id), loaded.Sessions.Select(x => x.Id));
            Assert.Equal(plan.MappingOverrides[0].ExerciseId, loaded.MappingOverrides[0].ExerciseId);
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    [Fact]
    public async Task UpdatesAnExistingPlanWithoutCreatingADuplicate()
    {
        var directory = CreateDirectory();
        try
        {
            var store = new JsonPlanStore(directory);
            var original = CreatePlan();
            await store.SaveAsync(original);
            await store.SaveAsync(original with { Name = "Updated plan" });

            var plans = await store.ListAsync();

            var saved = Assert.Single(plans);
            Assert.Equal("Updated plan", saved.Name);
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    [Fact]
    public async Task PreservesSessionOrderAndExerciseSelectionOrder()
    {
        var directory = CreateDirectory();
        try
        {
            var plan = CreatePlan();
            await new JsonPlanStore(directory).SaveAsync(plan);

            var loaded = await new JsonPlanStore(directory).GetAsync(plan.Id);

            Assert.Equal(new[] { "push", "pull" }, loaded!.Sessions.Select(s => s.Id));
            Assert.Equal(new[] { "bench-press", "overhead-press" }, loaded.Sessions[0].Exercises.Select(e => e.Id));
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    [Fact]
    public async Task KeepsUserOverridesSeparateFromCuratedCatalogReferences()
    {
        var directory = CreateDirectory();
        try
        {
            var plan = CreatePlan();
            await new JsonPlanStore(directory).SaveAsync(plan);

            var loaded = await new JsonPlanStore(directory).GetAsync(plan.Id);

            Assert.Equal("catalog-2026-12", loaded!.Sessions[0].Exercises[0].MappingRevision);
            Assert.Equal("bench-press", Assert.Single(loaded.MappingOverrides).ExerciseId);
            Assert.Equal(0.75m, Assert.Single(loaded.MappingOverrides[0].Contributions).Value);
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    [Fact]
    public async Task MigratesLegacyInlineOverridesToSeparateCollection()
    {
        var directory = CreateDirectory();
        try
        {
            var legacy = """
                {
                  "plans": [{
                    "id": "plan-1",
                    "name": "My plan",
                    "muscleTaxonomyRevision": "muscles-1",
                    "exerciseCatalogRevision": "catalog-1",
                    "sessions": [{
                      "id": "push",
                      "name": "Push",
                      "exercises": [{
                        "id": "bench-press",
                        "name": "Bench press",
                        "mappingRevision": "catalog-1",
                        "mappingOverride": {
                          "contributions": [{ "muscleId": "chest", "value": 0.75 }]
                        }
                      }]
                    }]
                  }]
                }
                """;
            await File.WriteAllTextAsync(Path.Combine(directory, "plans.json"), legacy);

            var loaded = await new JsonPlanStore(directory).GetAsync("plan-1");

            Assert.NotNull(loaded);
            Assert.Equal("catalog-1", loaded!.Sessions[0].Exercises[0].MappingRevision);
            Assert.Equal(0.75m, Assert.Single(loaded.MappingOverrides[0].Contributions).Value);
            using var json = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(directory, "plans.json")));
            Assert.Equal(JsonPlanStore.CurrentSchemaVersion, json.RootElement.GetProperty("schemaVersion").GetInt32());
            Assert.False(json.RootElement.GetProperty("plans")[0].GetProperty("sessions")[0]
                .GetProperty("exercises")[0].TryGetProperty("mappingOverride", out _));
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    [Fact]
    public async Task RejectsDuplicateExerciseSelectionsAndDoesNotPersistInvalidPlan()
    {
        var directory = CreateDirectory();
        try
        {
            var plan = CreatePlan();
            var invalid = plan with
            {
                Sessions = [new StoredSession("push", "Push",
                    [new StoredExerciseSelection("bench-press", "Bench", "catalog-1"),
                     new StoredExerciseSelection("BENCH-PRESS", "Bench duplicate", "catalog-1")])],
            };

            await Assert.ThrowsAsync<ArgumentException>(() => new JsonPlanStore(directory).SaveAsync(invalid));
            Assert.Empty(await new JsonPlanStore(directory).ListAsync());
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    [Fact]
    public async Task RejectsUnknownFutureSchemaInsteadOfOverwritingIt()
    {
        var directory = CreateDirectory();
        try
        {
            var path = Path.Combine(directory, "plans.json");
            await File.WriteAllTextAsync(path, """{"schemaVersion":99,"plans":[]}""");

            await Assert.ThrowsAsync<InvalidDataException>(() => new JsonPlanStore(directory).ListAsync());
            Assert.Equal("""{"schemaVersion":99,"plans":[]}""", await File.ReadAllTextAsync(path));
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    [Fact]
    public async Task ExportsAndRestoresACompleteBackupIntoAFreshStore()
    {
        var sourceDirectory = CreateDirectory();
        var destinationDirectory = CreateDirectory();
        try
        {
            var original = CreatePlan();
            var source = new JsonPlanStore(sourceDirectory);
            await source.SaveAsync(original);

            var backup = await source.ExportAsync();
            using var stream = new MemoryStream(backup);
            await new JsonPlanStore(destinationDirectory).RestoreAsync(stream);

            var restored = await new JsonPlanStore(destinationDirectory).GetAsync(original.Id);
            Assert.NotNull(restored);
            Assert.Equal(original.Name, restored!.Name);
            Assert.Equal(original.Sessions.Select(x => x.Id), restored.Sessions.Select(x => x.Id));
            Assert.Equal(original.MappingOverrides[0].ExerciseId, restored.MappingOverrides[0].ExerciseId);
        }
        finally
        {
            Directory.Delete(sourceDirectory, recursive: true);
            Directory.Delete(destinationDirectory, recursive: true);
        }
    }

    [Fact]
    public async Task RejectsInvalidBackupsWithoutChangingExistingPlans()
    {
        var directory = CreateDirectory();
        try
        {
            var store = new JsonPlanStore(directory);
            var original = CreatePlan();
            await store.SaveAsync(original);
            var path = Path.Combine(directory, "plans.json");
            var before = await File.ReadAllBytesAsync(path);
            var invalidBackups = new[]
            {
                "",
                "not json",
                """{"plans":[]}""",
                """{"schemaVersion":99,"plans":[]}""",
                """{"schemaVersion":1,"plans":[{"id":"broken"}]}"""
            };

            foreach (var invalidBackup in invalidBackups)
            {
                using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(invalidBackup));
                await Assert.ThrowsAsync<InvalidDataException>(() => store.RestoreAsync(stream));
                Assert.Equal(before, await File.ReadAllBytesAsync(path));
                Assert.Equal(original.Name, (await store.GetAsync(original.Id))!.Name);
            }
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    private static string CreateDirectory()
    {
        var directory = Path.Combine(Path.GetTempPath(), "training-plan-store-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return directory;
    }

    private static StoredPlan CreatePlan() => new(
        "plan-1",
        "My plan",
        "muscles-2026-12",
        "catalog-2026-12",
        [
            new StoredSession("push", "Push",
            [
                new StoredExerciseSelection("bench-press", "Bench press", "catalog-2026-12"),
                new StoredExerciseSelection("overhead-press", "Overhead press", "catalog-2026-12"),
            ]),
            new StoredSession("pull", "Pull", []),
        ],
        [
            new StoredMappingOverride("bench-press", [new StoredMuscleContribution("chest", 0.75m)]),
        ]);
}
