# MVP web application

The root route serves the responsive plan editor using the same-origin `/api` endpoints and the existing local JSON plan store. No separate frontend build is required.

## First-use flow

1. On first use, the application automatically creates "My training plan" with "Session 1" and opens the editor directly. No setup screen or plan-naming step is shown.
2. On later visits, open the first existing plan and its first session without changing stored data. If initialization fails, show an actionable retry state.
3. Search the curated exercise library and add selections. Unmapped catalog entries are labeled explicitly.
4. Review the anatomically arranged front/back illustrative muscle regions, coverage legend, and complete accessible list of muscle names, estimated percentages, and uncovered/partial/covered statuses. On narrow screens, switch between front and back views; every muscle remains selectable from the list.
5. Review ranked complementary exercises. Each suggestion explains its marginal gain and the muscle gaps it addresses. Choose **Add to session** to apply it.

Sessions are the primary navigation. They can be added and renamed from the workspace; session navigation selects the active session. Removing the active session is a contextual action that requires confirmation; the remaining session order is preserved, and removing the final session returns to the add-session empty state. On narrow screens, long session names remain reachable in the horizontally scrollable session strip. The interface does not show a plan list, plan selector, or plan create/rename/delete controls. For installations containing multiple legacy plans, the first plan in stored order is opened deterministically. All other plans remain intact in storage and accessible through the backward-compatible multi-plan APIs; the normal UI does not expose plan switching. The collapsed **Data & backup** disclosure below the workspace contains the backup and restore controls. It stays out of the default working view and expands on demand. Inside it, the backup panel downloads the current plan data or restores a selected JSON backup using the configured BackupKey. Restore clearly warns that it replaces all plans and requires explicit confirmation. The key is not saved by the browser UI. Coverage and recommendations refresh after edits. The MVP excludes sets, repetitions, load, effort, recovery, and performance tracking.

Contribution percentages are provisional planning estimates, not measured activation or prescriptions. The diagrams use selectable illustrative muscle-region shapes rather than point markers. Their boundaries are explanatory, not clinical anatomy. The adjacent text values and status labels remain the accessible source of truth; coverage state is communicated through both color and labels/borders.

## Run locally

```sh
dotnet run --project src/TrainingPlanOptimizer.Web
```

Open the local URL printed by ASP.NET Core. The API is documented in [api.md](api.md).
