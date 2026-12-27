using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace TrainingPlanOptimizer.Domain.Tests;

public sealed class ApplicationApiTests
{
    [Fact]
    public async Task Plan_session_catalog_and_analysis_workflows_are_session_scoped()
    {
        var dataDirectory = Path.Combine(Path.GetTempPath(), "training-plan-api-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dataDirectory);
        try
        {
            using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
                builder.ConfigureAppConfiguration((_, configuration) =>
                    configuration.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["DataDirectory"] = dataDirectory
                    })));
            using var client = factory.CreateClient();

            var createPlan = await client.PostAsJsonAsync("/api/plans", new { name = "Upper / lower" });
            Assert.Equal(HttpStatusCode.Created, createPlan.StatusCode);
            using var planJson = JsonDocument.Parse(await createPlan.Content.ReadAsStringAsync());
            var planId = planJson.RootElement.GetProperty("id").GetString()!;

            var createSession = await client.PostAsJsonAsync($"/api/plans/{planId}/sessions", new { name = "Upper A" });
            Assert.Equal(HttpStatusCode.Created, createSession.StatusCode);
            using var sessionJson = JsonDocument.Parse(await createSession.Content.ReadAsStringAsync());
            var sessionId = sessionJson.RootElement.GetProperty("id").GetString()!;

            var catalogResponse = await client.GetAsync("/api/catalog");
            catalogResponse.EnsureSuccessStatusCode();
            using var catalogJson = JsonDocument.Parse(await catalogResponse.Content.ReadAsStringAsync());
            var exerciseId = catalogJson.RootElement.GetProperty("exercises")[0].GetProperty("id").GetString()!;

            var addExercise = await client.PostAsync(
                $"/api/plans/{planId}/sessions/{sessionId}/exercises/{exerciseId}", content: null);
            Assert.Equal(HttpStatusCode.OK, addExercise.StatusCode);

            var duplicateExercise = await client.PostAsync(
                $"/api/plans/{planId}/sessions/{sessionId}/exercises/{exerciseId}", content: null);
            Assert.Equal(HttpStatusCode.Conflict, duplicateExercise.StatusCode);

            var coverageResponse = await client.GetAsync($"/api/plans/{planId}/sessions/{sessionId}/coverage");
            coverageResponse.EnsureSuccessStatusCode();
            using var coverageJson = JsonDocument.Parse(await coverageResponse.Content.ReadAsStringAsync());
            Assert.Equal(sessionId, coverageJson.RootElement.GetProperty("sessionId").GetString());
            Assert.NotEmpty(coverageJson.RootElement.GetProperty("muscles").EnumerateArray());

            var recommendationsResponse = await client.GetAsync(
                $"/api/plans/{planId}/sessions/{sessionId}/recommendations");
            recommendationsResponse.EnsureSuccessStatusCode();
            using var recommendationsJson = JsonDocument.Parse(await recommendationsResponse.Content.ReadAsStringAsync());
            Assert.Equal(sessionId, recommendationsJson.RootElement.GetProperty("sessionId").GetString());

            var otherSession = await client.PostAsJsonAsync(
                $"/api/plans/{planId}/sessions", new { name = "Lower A" });
            otherSession.EnsureSuccessStatusCode();
            using var otherSessionJson = JsonDocument.Parse(await otherSession.Content.ReadAsStringAsync());
            var otherSessionId = otherSessionJson.RootElement.GetProperty("id").GetString()!;
            var emptyCoverage = await client.GetAsync($"/api/plans/{planId}/sessions/{otherSessionId}/coverage");
            emptyCoverage.EnsureSuccessStatusCode();
            using var emptyCoverageJson = JsonDocument.Parse(await emptyCoverage.Content.ReadAsStringAsync());
            Assert.All(emptyCoverageJson.RootElement.GetProperty("muscles").EnumerateArray(),
                muscle => Assert.Equal(0m, muscle.GetProperty("coverage").GetDecimal()));
        }
        finally
        {
            if (Directory.Exists(dataDirectory)) Directory.Delete(dataDirectory, recursive: true);
        }
    }

    [Fact]
    public async Task Workspace_initialization_is_idempotent_under_concurrent_first_visits()
    {
        var dataDirectory = Path.Combine(Path.GetTempPath(), "training-plan-api-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dataDirectory);
        try
        {
            using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
                builder.ConfigureAppConfiguration((_, configuration) =>
                    configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["DataDirectory"] = dataDirectory })));
            using var client = factory.CreateClient();

            var visits = await Task.WhenAll(Enumerable.Range(0, 12)
                .Select(_ => client.GetFromJsonAsync<JsonElement>("/api/workspace")));
            var workspaceIds = visits.Select(item => item!.GetProperty("id").GetString()).Distinct().ToArray();
            Assert.Single(workspaceIds);

            var plans = await client.GetFromJsonAsync<JsonElement[]>("/api/plans");
            var plan = Assert.Single(plans!);
            Assert.Equal("My training plan", plan.GetProperty("name").GetString());
            var session = Assert.Single(plan.GetProperty("sessions").EnumerateArray());
            Assert.Equal("Session 1", session.GetProperty("name").GetString());
            Assert.Empty(session.GetProperty("exercises").EnumerateArray());

            var reload = await client.GetFromJsonAsync<JsonElement>("/api/workspace");
            Assert.Equal(workspaceIds[0], reload!.GetProperty("id").GetString());
            Assert.Single(await client.GetFromJsonAsync<JsonElement[]>("/api/plans") ?? []);
        }
        finally
        {
            if (Directory.Exists(dataDirectory)) Directory.Delete(dataDirectory, recursive: true);
        }
    }

    [Fact]
    public async Task Workspace_initialization_preserves_and_returns_existing_user_data()
    {
        var dataDirectory = Path.Combine(Path.GetTempPath(), "training-plan-api-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dataDirectory);
        try
        {
            using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
                builder.ConfigureAppConfiguration((_, configuration) =>
                    configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["DataDirectory"] = dataDirectory })));
            using var client = factory.CreateClient();

            var created = await client.PostAsJsonAsync("/api/plans", new { name = "My existing plan" });
            created.EnsureSuccessStatusCode();
            using var createdJson = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
            var planId = createdJson.RootElement.GetProperty("id").GetString()!;
            var sessionResponse = await client.PostAsJsonAsync($"/api/plans/{planId}/sessions", new { name = "Existing upper day" });
            sessionResponse.EnsureSuccessStatusCode();
            using var sessionJson = JsonDocument.Parse(await sessionResponse.Content.ReadAsStringAsync());
            var sessionId = sessionJson.RootElement.GetProperty("id").GetString()!;
            var secondPlan = await client.PostAsJsonAsync("/api/plans", new { name = "Another legacy plan" });
            secondPlan.EnsureSuccessStatusCode();

            var workspace = await client.GetFromJsonAsync<JsonElement>("/api/workspace");
            Assert.Equal(planId, workspace.GetProperty("id").GetString());
            Assert.Equal("My existing plan", workspace.GetProperty("name").GetString());
            Assert.Equal(sessionId, workspace.GetProperty("sessions")[0].GetProperty("id").GetString());
            var plans = await client.GetFromJsonAsync<JsonElement[]>("/api/plans");
            Assert.Equal(2, plans!.Length);
            Assert.Equal("Another legacy plan", plans[1].GetProperty("name").GetString());
        }
        finally
        {
            if (Directory.Exists(dataDirectory)) Directory.Delete(dataDirectory, recursive: true);
        }
    }

    [Fact]
    public async Task Home_page_serves_the_interactive_plan_editor()
    {
        using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        var response = await client.GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("Training Plan Optimizer", html);
        Assert.Contains("aria-label=\"Training sessions\"", html);
        Assert.DoesNotContain("Your plans", html);
        Assert.DoesNotContain("newPlan", html);
        Assert.DoesNotContain("renamePlan", html);
        Assert.DoesNotContain("deletePlan", html);
        Assert.Contains("Muscle coverage", html);
        Assert.Contains("Complementary exercises", html);
        Assert.Contains("data-muscle", html);
        Assert.Contains("muscleChooser", html);
        Assert.Contains("aria-pressed", html);
        Assert.Contains("Find exercises for", html);
        Assert.Contains("Front anatomy", html);
        Assert.Contains("Back anatomy", html);
        Assert.Contains("coverage-legend", html);
        Assert.Contains("view-switch", html);
        Assert.Contains("data-side", html);
        Assert.Contains("muscle-pick", html);
        Assert.Contains("upper-chest", html);
        Assert.Contains("lower-chest", html);
        Assert.Contains("spinal-erectors", html);
        Assert.Contains("abductors", html);
        Assert.Contains("adductors", html);
        Assert.DoesNotContain("""<circle class="muscle-pick""", html);

    }


    [Fact]
    public async Task Catalog_can_be_filtered_by_muscle_and_add_updates_session_coverage()
    {
        var dataDirectory = Path.Combine(Path.GetTempPath(), "training-plan-api-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dataDirectory);
        try
        {
            using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
                builder.ConfigureAppConfiguration((_, configuration) =>
                    configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["DataDirectory"] = dataDirectory })));
            using var client = factory.CreateClient();

            foreach (var (muscleId, expectedExercise) in new[]
            {
                ("upper-chest", "Seated machine chest press"),
                ("lats", "Pull-up")
            })
            {
                var response = await client.GetAsync($"/api/catalog?muscleId={muscleId}");
                response.EnsureSuccessStatusCode();
                using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                var exercises = json.RootElement.GetProperty("exercises").EnumerateArray().ToArray();
                Assert.Contains(expectedExercise, exercises.Select(x => x.GetProperty("name").GetString()));
                Assert.All(exercises, exercise =>
                    Assert.Contains(exercise.GetProperty("mapping").GetProperty("contributions").EnumerateArray(),
                        contribution => contribution.GetProperty("muscleId").GetString() == muscleId));
            }

            var noMatches = await client.GetAsync("/api/catalog?muscleId=not-a-taxonomy-muscle");
            noMatches.EnsureSuccessStatusCode();
            using var emptyJson = JsonDocument.Parse(await noMatches.Content.ReadAsStringAsync());
            Assert.Empty(emptyJson.RootElement.GetProperty("exercises").EnumerateArray());

            var planResponse = await client.PostAsJsonAsync("/api/plans", new { name = "Muscle picker test" });
            using var planJson = JsonDocument.Parse(await planResponse.Content.ReadAsStringAsync());
            var planId = planJson.RootElement.GetProperty("id").GetString()!;
            var sessionResponse = await client.PostAsJsonAsync($"/api/plans/{planId}/sessions", new { name = "Upper" });
            using var sessionJson = JsonDocument.Parse(await sessionResponse.Content.ReadAsStringAsync());
            var sessionId = sessionJson.RootElement.GetProperty("id").GetString()!;

            var before = await client.GetAsync($"/api/plans/{planId}/sessions/{sessionId}/coverage");
            using var beforeJson = JsonDocument.Parse(await before.Content.ReadAsStringAsync());
            Assert.Equal("Uncovered", beforeJson.RootElement.GetProperty("muscles").EnumerateArray()
                .Single(x => x.GetProperty("muscleId").GetString() == "upper-chest").GetProperty("status").GetString());

            var add = await client.PostAsync($"/api/plans/{planId}/sessions/{sessionId}/exercises/machine-chest-press-seated", null);
            Assert.Equal(HttpStatusCode.OK, add.StatusCode);
            var after = await client.GetAsync($"/api/plans/{planId}/sessions/{sessionId}/coverage");
            using var afterJson = JsonDocument.Parse(await after.Content.ReadAsStringAsync());
            Assert.True(afterJson.RootElement.GetProperty("muscles").EnumerateArray()
                .Single(x => x.GetProperty("muscleId").GetString() == "upper-chest").GetProperty("coverage").GetDecimal() > 0m);
        }
        finally
        {
            if (Directory.Exists(dataDirectory)) Directory.Delete(dataDirectory, recursive: true);
        }
    }

    [Fact]
    public async Task Backup_api_downloads_and_restores_plans_and_rejects_invalid_data()
    {
        var dataDirectory = Path.Combine(Path.GetTempPath(), "training-plan-api-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dataDirectory);
        try
        {
            using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
                builder.ConfigureAppConfiguration((_, configuration) =>
                    configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["DataDirectory"] = dataDirectory, ["BackupKey"] = "test-backup-secret" })));
            using var client = factory.CreateClient();

            var unauthorized = await client.GetAsync("/api/backup");
            Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
            client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", "test-backup-secret");

            var first = await client.PostAsJsonAsync("/api/plans", new { name = "Backup source" });
            first.EnsureSuccessStatusCode();
            var backupResponse = await client.GetAsync("/api/backup");
            backupResponse.EnsureSuccessStatusCode();
            Assert.Equal("application/json", backupResponse.Content.Headers.ContentType?.MediaType);
            Assert.Contains("training-plan-backup.json", backupResponse.Content.Headers.ContentDisposition?.FileName);

            var backup = await backupResponse.Content.ReadAsByteArrayAsync();
            var second = await client.PostAsJsonAsync("/api/plans", new { name = "Temporary plan" });
            second.EnsureSuccessStatusCode();
            var beforeRestore = await client.GetFromJsonAsync<JsonElement[]>("/api/plans");
            Assert.Equal(2, beforeRestore!.Length);

            using var validContent = new ByteArrayContent(backup);
            validContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/json");
            var restore = await client.PutAsync("/api/backup", validContent);
            Assert.Equal(HttpStatusCode.NoContent, restore.StatusCode);

            var afterRestore = await client.GetFromJsonAsync<JsonElement[]>("/api/plans");
            Assert.Single(afterRestore!);
            Assert.Equal("Backup source", afterRestore[0].GetProperty("name").GetString());

            using var invalidContent = new StringContent("""{"schemaVersion":99,"plans":[]}""",
                System.Text.Encoding.UTF8, "application/json");
            var invalidRestore = await client.PutAsync("/api/backup", invalidContent);
            Assert.Equal(HttpStatusCode.BadRequest, invalidRestore.StatusCode);
            var afterInvalidRestore = await client.GetFromJsonAsync<JsonElement[]>("/api/plans");
            Assert.Single(afterInvalidRestore!);
            Assert.Equal("Backup source", afterInvalidRestore[0].GetProperty("name").GetString());
        }
        finally
        {
            if (Directory.Exists(dataDirectory)) Directory.Delete(dataDirectory, recursive: true);
        }
    }

    [Fact]
    public async Task Invalid_plan_names_are_rejected_with_a_client_error()
    {
        var dataDirectory = Path.Combine(Path.GetTempPath(), "training-plan-api-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dataDirectory);
        try
        {
            using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
                builder.ConfigureAppConfiguration((_, configuration) =>
                    configuration.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["DataDirectory"] = dataDirectory
                    })));
            using var client = factory.CreateClient();
            var response = await client.PostAsJsonAsync("/api/plans", new { name = " " });
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
        finally
        {
            if (Directory.Exists(dataDirectory)) Directory.Delete(dataDirectory, recursive: true);
        }
    }
}
