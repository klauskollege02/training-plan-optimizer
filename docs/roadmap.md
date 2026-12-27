# Product roadmap

The MVP is a self-managed, single-user strength-training plan optimizer. It analyzes an existing plan's per-session muscle coverage and recommends a small, explainable set of complementary exercises. It does not prescribe sets, reps, load, effort, recovery, or generate a complete plan.

## Milestones

### M0 — Product and domain decisions (complete)
- Product scope, user workflows, per-session additive coverage, unique exercise selection, and curated contribution-estimate policy are documented.

### M1 — Working domain core
- Implement validated plan/session/exercise/muscle concepts in .NET.
- Ship a versioned, curated muscle taxonomy and a deliberately small exercise catalog with rationale and unmapped-state handling.
- Implement deterministic per-session coverage aggregation with a 1.0 cap and comprehensive tests.
- Implement explainable complementary-exercise ranking against uncovered/partially covered muscles.

### M2 — Usable local application
- Persist the single user's plans and sessions locally; keep deployment LAN-only.
- Expose plan/session/exercise-library workflows through a small application API.
- Deliver a responsive interface for plan editing, exercise selection, coverage visualization (front/back plus accessible text), and recommendation review/addition.

### M3 — Operational readiness
- Add backup/restore and migration guidance for local data.
- Add end-to-end/container smoke tests and document LAN-only deployment validation.
- Refine accessibility, error handling, and release documentation.

## Delivery rules

- Complete one issue at a time in dependency order; keep the permanent dispatcher issue open.
- Prefer small vertical slices with tests over broad scaffolding.
- Contribution values are planning estimates, not measured activation. Never promote illustrative fixture values as authoritative data; curated entries require a movement variant, rationale, provenance, reviewer, and revision date.
- Do not add performance tracking or training-dose prescriptions. The current public deployment is an existing delivery environment, not a reason to expand product scope; do not mutate production infrastructure.
- Keep at most 10 open issues total, including the dispatcher.
