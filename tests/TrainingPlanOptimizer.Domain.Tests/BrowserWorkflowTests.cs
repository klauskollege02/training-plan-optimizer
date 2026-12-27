using System.Text.Json.Nodes;
using Microsoft.Playwright;
using Xunit;

namespace TrainingPlanOptimizer.Domain.Tests;

public sealed class BrowserWorkflowTests
{
    [Fact]
    [Trait("Category", "Browser")]
    public async Task First_use_exercise_analysis_and_accessibility_workflow_is_operable()
    {
        var baseUrl = Environment.GetEnvironmentVariable("APP_BASE_URL")
            ?? throw new InvalidOperationException("APP_BASE_URL must point to the isolated test application.");

        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true });
        var page = await browser.NewPageAsync();
        await page.GotoAsync(baseUrl);
        // The curated starter catalog is fully mapped; inject one explicitly unmapped fixture
        // through the browser route so the UI's fallback state is still covered deterministically.
        await page.RouteAsync("**/api/catalog", async route =>
        {
            var response = await route.FetchAsync();
            var catalog = JsonNode.Parse(await response.TextAsync())!.AsObject();
            catalog["exercises"]!.AsArray().Add(JsonNode.Parse("""
                {"id":"unmapped-test-exercise","name":"Unmapped test exercise","movementVariant":"Test movement","rationale":"Synthetic UI fixture","provenance":"Browser test only","reviewer":"Test","revisionDate":"2026-12-27","reviewStatus":"provisional","mapping":{"source":"None","revision":"none","isMapped":false,"contributions":[]}}
                """));
            await route.FulfillAsync(new RouteFulfillOptions
            {
                Status = response.Status,
                ContentType = "application/json",
                Body = catalog.ToJsonString()
            });
        });

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Start with a plan" })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByText("No plans yet. Create one to begin.")).ToBeVisibleAsync();

        // Exercise the visible API-error state without touching a real service.
        await page.RouteAsync("**/api/plans", async route =>
        {
            if (route.Request.Method == "POST")
                await route.FulfillAsync(new RouteFulfillOptions
                {
                    Status = 500,
                    ContentType = "application/problem+json",
                    Body = "{\"detail\":\"Simulated API failure\"}"
                });
            else
                await route.ContinueAsync();
        });
        await page.GetByRole(AriaRole.Button, new() { Name = "Create your plan" }).ClickAsync();
        await page.GetByPlaceholder("Name").FillAsync("Browser verification plan");
        await page.GetByRole(AriaRole.Button, new() { Name = "Save" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Alert)).ToContainTextAsync("Simulated API failure");
        await page.UnrouteAsync("**/api/plans");

        // Create the plan and a session through the actual UI.
        await page.GetByRole(AriaRole.Button, new() { Name = "Create your plan" }).ClickAsync();
        await page.GetByPlaceholder("Name").FillAsync("Browser verification plan");
        await page.GetByRole(AriaRole.Button, new() { Name = "Save" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Browser verification plan" })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByText("No sessions yet. Add a session to begin.")).ToBeVisibleAsync();

        await page.Locator("#addSession").ClickAsync();
        await page.GetByPlaceholder("Name").FillAsync("Upper A");
        await page.GetByRole(AriaRole.Button, new() { Name = "Save" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Upper A" })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByText("No exercises selected. Add one from the library to see coverage.")).ToBeVisibleAsync();

        // Zero coverage is distinguishable and the full text list is available without the SVG.
        var upperChest = page.Locator("button.muscle[data-muscle='upper-chest']");
        await Assertions.Expect(upperChest).ToContainTextAsync("0% covered");
        await Assertions.Expect(upperChest).ToContainTextAsync("Uncovered");
        Assert.Equal("false", await upperChest.GetAttributeAsync("aria-pressed"));

        // An unmapped catalog entry remains visible and explicitly labelled.
        await page.Locator("#search").FillAsync("Unmapped test exercise");
        await Assertions.Expect(page.Locator("#catalog")).ToContainTextAsync("Unmapped — no estimate");

        // Add a known mapped exercise and confirm the coverage state changes from zero.
        await page.Locator("#search").FillAsync("Seated machine chest press");
        await page.Locator("#catalog button[data-add]").First.ClickAsync();
        await Assertions.Expect(page.Locator("#selected")).ToContainTextAsync("Seated machine chest press");
        await Assertions.Expect(upperChest).Not.ToContainTextAsync("Uncovered");
        await Assertions.Expect(upperChest).ToContainTextAsync("Partial");

        // Add the remaining curated chest movements to exercise the fully covered state.
        await page.Locator("#search").FillAsync("Barbell bench press");
        await page.Locator("#catalog button[data-add]").First.ClickAsync();
        await Assertions.Expect(page.Locator("#selected")).ToContainTextAsync("Barbell bench press");
        await page.Locator("#search").FillAsync("Incline dumbbell press");
        await page.Locator("#catalog button[data-add]").First.ClickAsync();
        await Assertions.Expect(page.Locator("#selected")).ToContainTextAsync("Incline dumbbell press");
        await Assertions.Expect(upperChest).ToContainTextAsync("100% covered");
        await Assertions.Expect(upperChest).ToContainTextAsync("Covered");

        // SVG regions expose an accessible name and keyboard activation; the text list is the alternative.
        await page.RouteAsync("**/api/catalog?muscleId=*", async route =>
        {
            await Task.Delay(300);
            await route.ContinueAsync();
        });
        var svgMuscle = page.Locator("path.muscle-pick[data-muscle='upper-chest']").First;
        Assert.Equal("button", await svgMuscle.GetAttributeAsync("role"));
        Assert.False(string.IsNullOrWhiteSpace(await svgMuscle.GetAttributeAsync("aria-label")));
        Assert.Equal("0", await svgMuscle.GetAttributeAsync("tabindex"));
        await svgMuscle.FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Assertions.Expect(page.Locator("#muscleChooser")).ToBeVisibleAsync();

        // Loading is announced while muscle-specific exercise matches are fetched.
        await Assertions.Expect(page.Locator("#muscleChooser")).ToHaveAttributeAsync("aria-busy", "true");
        await Assertions.Expect(page.Locator("#muscleChooser")).ToContainTextAsync("Finding suitable exercises");
        await Assertions.Expect(page.Locator("#muscleChooser")).ToHaveAttributeAsync("aria-busy", "false");
        await page.UnrouteAsync("**/api/catalog?muscleId=*");

        // Recommendations require an explicit user action before changing the session.
        var recommendation = page.Locator("#recommendations button[data-recommend]").First;
        await Assertions.Expect(recommendation).ToBeVisibleAsync();
        var before = await page.Locator("#selected .exercise").CountAsync();
        await recommendation.ClickAsync();
        await Assertions.Expect(page.Locator("#selected .exercise")).ToHaveCountAsync(before + 1);

        // Removal is also an explicit, reversible UI action.
        await page.Locator("#selected button[data-remove]").First.ClickAsync();
        await Assertions.Expect(page.Locator("#selected .exercise")).ToHaveCountAsync(before);
    }
}
