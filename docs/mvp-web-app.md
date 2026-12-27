# MVP web application

The root route serves the responsive plan editor using the same-origin `/api` endpoints and the existing local JSON plan store. No separate frontend build is required.

## First-use flow

1. Create a named plan and add a session.
2. Search the curated exercise library and add selections. Unmapped catalog entries are labeled explicitly.
3. Review the front/back illustrative coverage views and the complete accessible list of muscle names, estimated percentages, and uncovered/partial/covered statuses.
4. Review ranked complementary exercises. Each suggestion explains its marginal gain and the muscle gaps it addresses. Choose **Add to session** to apply it.

Plans and sessions can be renamed; plans can be deleted. Coverage and recommendations refresh after edits. The MVP excludes sets, repetitions, load, effort, recovery, and performance tracking.

Contribution percentages are provisional planning estimates, not measured activation or prescriptions. The diagrams are illustrative; the adjacent text values are the accessible source of truth.

## Run locally

```sh
dotnet run --project src/TrainingPlanOptimizer.Web
```

Open the local URL printed by ASP.NET Core. The API is documented in [api.md](api.md).
