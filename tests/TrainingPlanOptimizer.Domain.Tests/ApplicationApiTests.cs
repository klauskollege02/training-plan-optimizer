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
    public async Task Home_page_serves_the_interactive_plan_editor()
    {
        using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        var response = await client.GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("Training Plan Optimizer", html);
        Assert.Contains("Muscle coverage", html);
        Assert.Contains("Complementary exercises", html);\n        Assert.Contains("data-muscle", html);\n        Assert.Contains("muscleChooser", html);\n        Assert.Contains("aria-pressed", html);\n        Assert.Contains("Find exercises for", html);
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
