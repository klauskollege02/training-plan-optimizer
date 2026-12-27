# Product roadmap

The MVP is a self-managed, single-user strength-training plan optimizer. It analyzes per-session muscle coverage and recommends a small, explainable set of complementary exercises. It does not prescribe sets, reps, load, effort, recovery, or training volume.

## Product direction

**Single-plan-first UX.** The application should open directly into one working plan and its sessions. Do not expose a plan dashboard, plan library, prominent plan selector, archive, duplicate, or plan-switching workflow. If no plan exists, initialize a sensible default workspace so the user can start adding exercises immediately.

This is a UX decision, not a data-model migration: retain multi-plan persistence and API compatibility, and preserve legacy plans. Revisit multi-plan UX only if actual user feedback demonstrates a need.

Backup and restore remain available for data safety, but are secondary maintenance actions. They must not compete visually with the exercise/session/coverage workflow.

## Milestones

### M0 — Product and domain decisions (complete)
- Product scope, per-session additive coverage, unique exercise selection, and curated contribution-estimate policy are documented.

### M1 — Working domain core (complete)
- Validated plan/session/exercise/muscle concepts, curated taxonomy/catalog, deterministic coverage, and explainable complementary-exercise ranking.

### M2 — Usable application (complete)
- Persist plans and sessions; expose API workflows; deliver responsive editing, exercise selection, coverage visualization, and recommendation review/addition.

### M3 — Operational readiness (complete)
- Backup/restore API and migration guidance.
- End-to-end/browser/container smoke tests and automated release evidence.
- Accessibility, error handling, and release documentation.

### M4 — UX-first single-plan experience (active)
Deliver in dependency order, one issue at a time:
- #42: Remove first-use plan setup with an automatic single-plan workspace. (complete)
- #43: Simplify navigation around one active training plan. (complete)
- #44: Move backup and restore into discreet advanced settings. (complete)
- #45: Refine session, exercise discovery, and coverage information hierarchy.
- #46: Polish session navigation and small-screen interaction patterns.

## UX quality bar

Every UI change must be evaluated from the user's point of view, not only from implementation convenience:
- Reduce steps, decisions, and cognitive load in the primary workflow.
- Make the next useful action obvious; avoid setup gates and empty-state dead ends.
- Establish a clear hierarchy: sessions and selected exercises first, then coverage and useful recommendations; occasional maintenance features stay secondary.
- Design and test desktop and narrow mobile layouts, keyboard navigation, focus, accessible names/states, and screen-reader feedback.
- Give loading, empty, no-results, success, and error states distinct, actionable treatments.
- Prefer coherent end-to-end flows over isolated controls or cosmetic tweaks.
- Use Playwright browser tests for interaction regressions and visual evidence where practical. CI evidence is valuable, but does not substitute for the user's own real-browser inspection when that access path becomes available.
- Preserve existing user data and API compatibility unless a separately justified migration is approved.

## Delivery rules

- Complete one issue at a time in dependency order; keep the permanent dispatcher issue open.
- At most 10 open issues total, including the dispatcher.
- Prefer small, complete vertical slices with tests and documentation.
- Treat UX as the primary product quality criterion for M4; challenge unnecessary UI, not just improve its styling.
- Contribution values are planning estimates, not measured activation. Curated entries require movement variant, rationale, provenance, reviewer, and revision date.
- Do not add performance tracking or training-dose prescriptions.
