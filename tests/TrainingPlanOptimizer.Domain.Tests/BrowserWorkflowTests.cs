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
        // Keep the unmapped fallback state deterministic while the starter catalog is fully mapped.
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
        var workspaceAttempts = 0;
        await page.RouteAsync("**/api/workspace", async route =>
        {
            if (workspaceAttempts++ == 0)
                await route.FulfillAsync(new RouteFulfillOptions
                {
                    Status = 500,
                    ContentType = "application/problem+json",
                    Body = """{"detail":"Simulated workspace initialization failure"}"""
                });
            else
                await route.ContinueAsync();
        });
        await page.GotoAsync(baseUrl);
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Couldn’t open your workspace" })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Try again" })).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Try again" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Session 1" })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Add session" })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Your plans" })).ToHaveCountAsync(0);
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Session 1" })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByText("No exercises selected. Add one from the library to see coverage.")).ToBeVisibleAsync();
        await page.UnrouteAsync("**/api/workspace");

        // A reload resumes the same workspace rather than creating a second starter plan.
        await page.ReloadAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Session 1" })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Add session" })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Your plans" })).ToHaveCountAsync(0);
        await using (var plansResponse = await page.APIRequest.GetAsync(baseUrl + "/api/plans"))
        using (var plansJson = System.Text.Json.JsonDocument.Parse(await plansResponse.TextAsync()))
        {
            Assert.Single(plansJson.RootElement.EnumerateArray());
            Assert.Single(plansJson.RootElement[0].GetProperty("sessions").EnumerateArray());
        }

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


    [Fact]
    [Trait("Category", "Browser")]
    public async Task Existing_plan_data_opens_directly_without_creating_a_starter_plan()
    {
        var baseUrl = Environment.GetEnvironmentVariable("APP_BASE_URL")
            ?? throw new InvalidOperationException("APP_BASE_URL must point to the isolated test application.");

        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true });
        var page = await browser.NewPageAsync();
        await page.RouteAsync("**/api/workspace", route => route.FulfillAsync(new RouteFulfillOptions
        {
            Status = 200,
            ContentType = "application/json",
            Body = """{"id":"legacy-plan","name":"Existing strength plan","sessions":[{"id":"legacy-session","name":"Upper A","exercises":[]}]}"""
        }));
        await page.RouteAsync("**/api/plans", route => route.FulfillAsync(new RouteFulfillOptions
        {
            Status = 200,
            ContentType = "application/json",
            Body = """[{"id":"legacy-plan","name":"Existing strength plan","sessions":[{"id":"legacy-session","name":"Upper A","exercises":[]}]},{"id":"legacy-second","name":"Legacy second plan","sessions":[{"id":"legacy-second-session","name":"Lower B","exercises":[]}]}]"""
        }));
        await page.RouteAsync("**/api/plans/legacy-plan/sessions/legacy-session/coverage", route => route.FulfillAsync(new RouteFulfillOptions
        {
            Status = 200,
            ContentType = "application/json",
            Body = """{"sessionId":"legacy-session","sessionName":"Upper A","muscles":[{"muscleId":"upper-chest","name":"Upper chest","group":"chest","coverage":0,"remainingGap":1,"status":"Uncovered"}],"unmappedExerciseIds":[]}"""
        }));
        await page.RouteAsync("**/api/plans/legacy-plan/sessions/legacy-session/recommendations", route => route.FulfillAsync(new RouteFulfillOptions
        {
            Status = 200,
            ContentType = "application/json",
            Body = """{"sessionId":"legacy-session","sessionName":"Upper A","recommendations":[]}"""
        }));

        await page.GotoAsync(baseUrl);
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Upper A" })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Upper A" })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Your plans" })).ToHaveCountAsync(0);
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Create plan" })).ToHaveCountAsync(0);
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Rename plan" })).ToHaveCountAsync(0);
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Delete plan" })).ToHaveCountAsync(0);
        await Assertions.Expect(page.GetByText("Legacy second plan")).ToHaveCountAsync(0);
    }

    [Fact]
    [Trait("Category", "Browser")]
    public async Task Sessions_are_the_primary_navigation_and_can_be_switched_without_plan_management()
    {
        var baseUrl = Environment.GetEnvironmentVariable("APP_BASE_URL")
            ?? throw new InvalidOperationException("APP_BASE_URL must point to the isolated test application.");

        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true });
        var page = await browser.NewPageAsync();

        await page.RouteAsync("**/api/workspace", route => route.FulfillAsync(new RouteFulfillOptions
        {
            Status = 200,
            ContentType = "application/json",
            Body = """{"id":"single-plan","name":"My training plan","sessions":[{"id":"session-one","name":"Session 1","exercises":[]},{"id":"session-two","name":"Lower A","exercises":[]}]}"""
        }));
        await page.RouteAsync("**/api/catalog", route => route.FulfillAsync(new RouteFulfillOptions
        {
            Status = 200,
            ContentType = "application/json",
            Body = """{"exercises":[]}"""
        }));
        await page.RouteAsync("**/api/plans/single-plan/sessions/*/coverage", route => route.FulfillAsync(new RouteFulfillOptions
        {
            Status = 200,
            ContentType = "application/json",
            Body = """{"sessionId":"session-one","sessionName":"Session 1","muscles":[],"unmappedExerciseIds":[]}"""
        }));
        await page.RouteAsync("**/api/plans/single-plan/sessions/*/recommendations", route => route.FulfillAsync(new RouteFulfillOptions
        {
            Status = 200,
            ContentType = "application/json",
            Body = """{"sessionId":"session-one","sessionName":"Session 1","recommendations":[]}"""
        }));

        await page.GotoAsync(baseUrl);
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Session 1" })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Lower A" })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Your plans" })).ToHaveCountAsync(0);

        await page.GetByRole(AriaRole.Button, new() { Name = "Lower A" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Lower A" })).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Session 1" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Session 1" })).ToBeVisibleAsync();

        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Create plan" })).ToHaveCountAsync(0);
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Rename plan" })).ToHaveCountAsync(0);
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Delete plan" })).ToHaveCountAsync(0);
    }

    [Fact]
    [Trait("Category", "Browser")]
    public async Task Backup_and_restore_controls_are_secure_accessible_and_confirm_destructive_restore()
    {
        var baseUrl = Environment.GetEnvironmentVariable("APP_BASE_URL")
            ?? throw new InvalidOperationException("APP_BASE_URL must point to the isolated test application.");

        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true });
        var page = await browser.NewPageAsync();
        var restoreRequests = 0;
        string? lastRestoreBody = null;
        string? lastRestoreAuthorization = null;
        string? downloadAuthorization = null;

        await page.RouteAsync("**/api/backup", async route =>
        {
            var authorization = route.Request.Headers.TryGetValue("authorization", out var value) ? value : "";
            if (route.Request.Method == "GET")
            {
                downloadAuthorization = authorization;
                if (authorization != "Bearer correct-key")
                {
                    await route.FulfillAsync(new RouteFulfillOptions { Status = 401, Body = "" });
                    return;
                }

                await route.FulfillAsync(new RouteFulfillOptions
                {
                    Status = 200,
                    ContentType = "application/json",
                    Headers = new Dictionary<string, string> { ["Content-Disposition"] = "attachment; filename=training-plan-backup.json" },
                    Body = "{\"schemaVersion\":1,\"plans\":[]}"
                });
                return;
            }

            restoreRequests++;
            lastRestoreAuthorization = authorization;
            lastRestoreBody = route.Request.PostData;
            if (authorization != "Bearer correct-key")
            {
                await route.FulfillAsync(new RouteFulfillOptions { Status = 401, Body = "" });
                return;
            }
            if (lastRestoreBody?.Contains("invalid", StringComparison.OrdinalIgnoreCase) == true)
            {
                await route.FulfillAsync(new RouteFulfillOptions
                {
                    Status = 400,
                    ContentType = "application/problem+json",
                    Body = "{\"detail\":\"Backup rejected: unsupported schema version.\"}"
                });
                return;
            }
            await route.FulfillAsync(new RouteFulfillOptions { Status = 204, Body = "" });
        });

        await page.GotoAsync(baseUrl);
        var settings = page.Locator("details.backup-settings");
        var disclosure = page.Locator("details.backup-settings > summary");
        await Assertions.Expect(disclosure).ToBeVisibleAsync();
        Assert.False(await settings.EvaluateAsync<bool>("element => element.open"));
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Backup and restore" })).ToBeHiddenAsync();
        await Assertions.Expect(page.GetByLabel("Backup key")).ToBeHiddenAsync();
        await Assertions.Expect(page.GetByLabel("Backup file to restore")).ToBeHiddenAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Download backup" })).ToBeHiddenAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Restore selected backup" })).ToBeHiddenAsync();

        // The native disclosure is keyboard-operable and exposes its expanded state.
        await disclosure.FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        Assert.True(await settings.EvaluateAsync<bool>("element => element.open"));
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Backup and restore" })).ToBeVisibleAsync();
        await page.Keyboard.PressAsync("Space");
        Assert.False(await settings.EvaluateAsync<bool>("element => element.open"));
        await Assertions.Expect(page.GetByLabel("Backup key")).ToBeHiddenAsync();
        await disclosure.ClickAsync();
        Assert.True(await settings.EvaluateAsync<bool>("element => element.open"));

        var key = page.GetByLabel("Backup key");

        // Incorrect credentials produce actionable feedback and are cleared from the field.
        await key.FillAsync("wrong-secret");
        await page.GetByRole(AriaRole.Button, new() { Name = "Download backup" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Alert)).ToContainTextAsync("Backup authorization failed");
        Assert.Equal("", await key.InputValueAsync());
        Assert.DoesNotContain("wrong-secret", await page.Locator("body").InnerTextAsync());

        // The download button can be operated from the keyboard and sends the bearer token.
        await key.FillAsync("correct-key");
        var downloadTask = page.WaitForDownloadAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Download backup" }).FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        var download = await downloadTask;
        Assert.Equal("training-plan-backup.json", download.SuggestedFilename);
        Assert.Equal("Bearer correct-key", downloadAuthorization);
        Assert.Equal("", await key.InputValueAsync());

        var file = page.Locator("#backupFile");
        await file.SetInputFilesAsync(new FilePayload
        {
            Name = "training-plan-backup.json",
            MimeType = "application/json",
            Buffer = System.Text.Encoding.UTF8.GetBytes("{\"schemaVersion\":1,\"plans\":[]}")
        });

        // A dismissed confirmation must not issue a restore request.
        await key.FillAsync("correct-key");
        await page.GetByRole(AriaRole.Button, new() { Name = "Restore selected backup" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("Restore cancelled");
        Assert.Equal(0, restoreRequests);
        Assert.Equal("", await key.InputValueAsync());

        // Invalid backup feedback does not reveal the bearer secret.
        await file.SetInputFilesAsync(new FilePayload
        {
            Name = "invalid.json",
            MimeType = "application/json",
            Buffer = System.Text.Encoding.UTF8.GetBytes("{\"invalid\":true}")
        });
        await key.FillAsync("correct-key");
        page.Dialog += async (_, dialog) => await dialog.AcceptAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Restore selected backup" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Alert)).ToContainTextAsync("Backup rejected: unsupported schema version");
        Assert.Equal("", await key.InputValueAsync());
        Assert.DoesNotContain("correct-key", await page.Locator("body").InnerTextAsync());

        // A valid backup is sent only after confirmation and uses the bearer header.
        await file.SetInputFilesAsync(new FilePayload
        {
            Name = "training-plan-backup.json",
            MimeType = "application/json",
            Buffer = System.Text.Encoding.UTF8.GetBytes("{\"schemaVersion\":1,\"plans\":[]}")
        });
        await key.FillAsync("correct-key");
        await page.GetByRole(AriaRole.Button, new() { Name = "Restore selected backup" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("Backup restored successfully");
        Assert.Equal(2, restoreRequests);
        Assert.Equal("Bearer correct-key", lastRestoreAuthorization);
        Assert.Contains("schemaVersion", lastRestoreBody);
        Assert.Equal("", await key.InputValueAsync());
    }

    [Fact]
    [Trait("Category", "Browser")]
    public async Task Session_navigation_handles_long_names_and_confirms_removal_on_mobile()
    {
        var baseUrl = Environment.GetEnvironmentVariable("APP_BASE_URL")
            ?? throw new InvalidOperationException("APP_BASE_URL must point to the isolated test application.");
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true });
        var page = await browser.NewPageAsync(new BrowserNewPageOptions { ViewportSize = new ViewportSize { Width = 390, Height = 844 } });
        var sessions = new List<(string Id, string Name)> { ("session-one", "Upper body — long name that should remain reachable"), ("session-two", "Lower A"), ("session-three", "Full body") };
        var deleteRequests = 0;
        await page.RouteAsync("**/api/workspace", route => route.FulfillAsync(new RouteFulfillOptions
        {
            Status = 200, ContentType = "application/json",
            Body = System.Text.Json.JsonSerializer.Serialize(new { id = "single-plan", name = "My training plan", sessions = sessions.Select(s => new { id = s.Id, name = s.Name, exercises = Array.Empty<object>() }) })
        }));
        await page.RouteAsync("**/api/catalog", route => route.FulfillAsync(new RouteFulfillOptions { Status = 200, ContentType = "application/json", Body = """{"exercises":[]}""" }));
        await page.RouteAsync("**/api/plans/single-plan/sessions/*/coverage", route => route.FulfillAsync(new RouteFulfillOptions { Status = 200, ContentType = "application/json", Body = """{"sessionId":"session-one","sessionName":"Session","muscles":[],"unmappedExerciseIds":[]}""" }));
        await page.RouteAsync("**/api/plans/single-plan/sessions/*/recommendations", route => route.FulfillAsync(new RouteFulfillOptions { Status = 200, ContentType = "application/json", Body = """{"sessionId":"session-one","sessionName":"Session","recommendations":[]}""" }));
        await page.RouteAsync("**/api/plans/single-plan/sessions", async route =>
        {
            if (route.Request.Method != "POST") { await route.ContinueAsync(); return; }
            using var body = System.Text.Json.JsonDocument.Parse(route.Request.PostData!);
            var name = body.RootElement.GetProperty("name").GetString()!;
            sessions.Add(("session-new", name));
            await route.FulfillAsync(new RouteFulfillOptions
            {
                Status = 201, ContentType = "application/json",
                Body = System.Text.Json.JsonSerializer.Serialize(new { id = "session-new", name, exercises = Array.Empty<object>() })
            });
        });
        await page.RouteAsync("**/api/plans/single-plan/sessions/*", async route =>
        {
            if (route.Request.Url.EndsWith("/coverage", StringComparison.Ordinal))
            {
                await route.FulfillAsync(new RouteFulfillOptions { Status = 200, ContentType = "application/json", Body = """{"sessionId":"session","sessionName":"Session","muscles":[],"unmappedExerciseIds":[]}""" });
                return;
            }
            if (route.Request.Url.EndsWith("/recommendations", StringComparison.Ordinal))
            {
                await route.FulfillAsync(new RouteFulfillOptions { Status = 200, ContentType = "application/json", Body = """{"sessionId":"session","sessionName":"Session","recommendations":[]}""" });
                return;
            }
            var id = route.Request.Url.Split('/').Last();
            if (route.Request.Method == "DELETE")
            {
                deleteRequests++;
                sessions.RemoveAll(s => s.Id == id);
                await route.FulfillAsync(new RouteFulfillOptions { Status = 204, Body = "" });
                return;
            }
            if (route.Request.Method == "PUT")
            {
                using var body = System.Text.Json.JsonDocument.Parse(route.Request.PostData!);
                var name = body.RootElement.GetProperty("name").GetString()!;
                var index = sessions.FindIndex(s => s.Id == id);
                sessions[index] = (id, name);
                await route.FulfillAsync(new RouteFulfillOptions { Status = 200, ContentType = "application/json", Body = System.Text.Json.JsonSerializer.Serialize(new { id, name }) });
                return;
            }
            await route.ContinueAsync();
        });
        await page.GotoAsync(baseUrl);
        var nav = page.GetByRole(AriaRole.Navigation, new() { Name = "Training sessions" });
        var longSession = nav.GetByRole(AriaRole.Button, new() { Name = sessions[0].Name });
        await Assertions.Expect(longSession).ToBeVisibleAsync();
        Assert.Equal("page", await longSession.GetAttributeAsync("aria-current"));
        Assert.True(await nav.EvaluateAsync<bool>("el => el.scrollWidth > el.clientWidth"));
        Assert.Equal(0, await page.EvaluateAsync<int>("() => document.documentElement.scrollWidth - document.documentElement.clientWidth"));

        // Create and rename a session; the updated label and order survive workspace reloads.
        await page.GetByRole(AriaRole.Button, new() { Name = "Add session" }).ClickAsync();
        await page.GetByPlaceholder("Name").FillAsync("New session");
        await page.GetByRole(AriaRole.Button, new() { Name = "Save" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "New session" })).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Rename session" }).ClickAsync();
        await page.GetByPlaceholder("Name").FillAsync("Renamed session");
        await page.GetByRole(AriaRole.Button, new() { Name = "Save" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Renamed session" })).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = sessions[0].Name }).ClickAsync();

        var acceptDelete = false;
        page.Dialog += async (_, dialog) => { if (acceptDelete) await dialog.AcceptAsync(); else await dialog.DismissAsync(); };
        await page.GetByRole(AriaRole.Button, new() { Name = "Remove session" }).ClickAsync();
        Assert.Equal(0, deleteRequests);
        await Assertions.Expect(longSession).ToBeVisibleAsync();
        acceptDelete = true;
        await page.GetByRole(AriaRole.Button, new() { Name = "Remove session" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Lower A" })).ToBeVisibleAsync();
        Assert.Equal(1, deleteRequests);
        Assert.Equal(new[] { "session-two", "session-three", "session-new" }, sessions.Select(s => s.Id));
        await page.GetByRole(AriaRole.Button, new() { Name = "Lower A" }).FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Lower A" })).ToBeVisibleAsync();
    }

}
