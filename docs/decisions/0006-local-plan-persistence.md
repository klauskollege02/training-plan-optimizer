# Decision 0006: Local plan persistence

- Status: Accepted
- Date: 2026-12-27

## Context

The MVP is a single-user, self-managed application. Plans and sessions must survive container restarts, while curated exercise data remains versioned and user mapping overrides must not overwrite shared defaults. The initial persistence slice should avoid an external database service and operational credentials.

## Decision

Use a versioned JSON document stored in the application's configured local data directory. Store each plan's sessions and exercise selections together with the muscle-taxonomy and exercise-catalog revision references. Store user mapping overrides in a separate plan-level collection; curated mapping revisions remain references to the catalog and are never rewritten by an override.

Writes are serialized within the process, written to a temporary file in the same directory, flushed, and atomically renamed over the previous document. The document carries an explicit schema version. Migrations are sequential and unknown future versions or malformed data fail closed rather than silently discarding user data.

By default, the application stores the document under the current user's Environment.SpecialFolder.LocalApplicationData/TrainingPlanOptimizer directory. The DataDirectory application configuration key overrides this location. Deployments must mount the configured directory on persistent local storage.

## Consequences

- No database server, credentials, or network endpoint is required for the single-user MVP.
- The whole document is rewritten for each change; this is appropriate for the expected small dataset but not for concurrent multi-user workloads.
- Atomic replacement protects against partially written documents, but does not replace backups. Backup/restore guidance remains M3 work.
- The store serializes writes within one process. It is not intended for multiple application replicas sharing the same file.
