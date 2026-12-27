# Decision 0007: HTTP application API boundaries

- **Status:** Accepted
- **Date:** 2026-12-27

## Context

The domain already calculates deterministic per-session coverage and explainable complementary recommendations, and the local JSON store persists the single user's plans and ordered session selections. The web host still exposes only its root and health endpoints, preventing the documented workflows and future UI from using those capabilities.

## Decision

Expose a small ASP.NET Core minimal API under `/api` for plan/session CRUD, session ordering, curated catalog browsing, exercise selection, per-session coverage, and per-session recommendations.

The API uses the existing `IPlanStore` as its persistence boundary and the existing domain services for analysis. It translates stored exercise selections into domain exercises using the current curated catalog plus plan-owned mapping overrides. Coverage and recommendation results are calculated on demand and are not persisted. Recommendation endpoints are read-only; adding an exercise always requires an explicit selection request.

The API is single-user and independent of public hosting assumptions. It does not introduce authentication, multi-tenancy, training-dose fields, or unrelated workout-planning functionality.

## Consequences

- A future UI can consume stable JSON workflows without embedding domain rules.
- Duplicate exercise selections return a conflict rather than inflating additive coverage.
- Empty and unmapped states remain explicit in analysis responses.
- API integration tests exercise the real HTTP pipeline with an isolated data directory.
- Any future API contract changes should update `docs/api.md` and its integration tests.
