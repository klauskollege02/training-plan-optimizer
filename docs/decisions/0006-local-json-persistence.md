# 0006: Local JSON persistence for the single-user plan

- **Status:** Accepted
- **Date:** 2026-12-27

## Context

The MVP stores one user's plan, named sessions, selected exercise snapshots, and user-owned mapping overrides. It runs as a self-managed container. The store should require no separate service and remain easy to back up and inspect.

## Options considered

- **SQLite:** robust transactions, indexes, and concurrent access, but adds a native database dependency and migration tooling for a single small plan.
- **External database service:** unnecessary operational work and another service to secure and back up.
- **Versioned JSON document:** no runtime service or package dependency, portable backup, and adequate for the single-user/small-data workload. Atomic replacement prevents readers from observing a partially written document.

## Decision

Use a versioned JSON document written to a configurable local file path by `JsonTrainingPlanStore`. Keep persistence in a separate infrastructure assembly and use explicit DTOs rather than serializing domain objects directly. Save the plan's session ordering and selected exercise mapping snapshots, including each curated mapping revision. Persist user mapping overrides in a distinct collection and reject curated mappings in that collection; this prevents an override from replacing curated catalog data.

Schema migrations run when loading older documents. The initial migration upgrades the original plan-only document (schema version 0, with no override collection) to version 1. Writes use a temporary file in the same directory followed by atomic replacement.

The store is intentionally single-process and single-user. It does not provide multi-writer coordination, remote synchronization, or encryption. The host chooses the data path; container deployments must mount a durable writable volume at that path.

## Consequences

- No database server, ORM, or third-party persistence package is required.
- The JSON file can be copied for backup while the application is stopped. Restore by replacing the file while the application is stopped.
- The host is responsible for durable storage, file permissions, backup frequency, and restore testing.
- Derived coverage and recommendation results are not persisted; they are recalculated from the stored session and the current domain services.
