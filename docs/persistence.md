# Local persistence

The MVP stores one user's plan in a versioned JSON document. The implementation is in `TrainingPlanOptimizer.Persistence` and uses only the .NET runtime; no database service or extra NuGet package is required.

## Data path

The web host registers `JsonTrainingPlanStore` using the `TRAINING_PLAN_DATA_PATH` environment variable, defaulting to `/data/training-plan.json`. The store resolves the path to an absolute path and creates the parent directory when saving. Mount a writable durable volume at `/data` (or configure a different path); the storage library does not silently place data in the container's ephemeral application directory.

For a container deployment, configure the host to use a writable mount backed by durable storage, for example `/data/training-plan.json`, and mount the host's persistent volume at `/data`. The actual mount and path are deployment configuration, not committed secrets or cluster manifests.

## Stored data

- Plan ID and name.
- Ordered named sessions.
- Selected exercise snapshots and their mapping source, revision, and muscle contributions.
- User-owned mapping overrides in a separate collection from curated catalog snapshots.

Coverage and recommendation results are derived and are not stored. They are recalculated from the selected session and the current domain services.

## Schema evolution and safety

The JSON envelope has an integer `schemaVersion`. Loading a version-0 plan-only document migrates it to version 1 and adds an empty mapping-override collection. Unknown future versions are rejected rather than overwritten. A successful migration is written back using a temporary file and atomic replacement.

Writes are serialized within a store instance and use a temporary file in the same directory before replacing the target. Keep the application to one writer process; this implementation does not coordinate multiple replicas or processes.

## Backup and restore

The JSON document is the complete user data set. Stop the application before copying it for a consistent backup. Store backups outside the container writable layer and protect them with the same access controls as the running application. To restore, stop the application and replace the configured JSON file with the backup, then restart and verify the plan and session ordering.

The repository does not create backups automatically. The host operator owns backup retention, encryption, storage durability, file permissions, and restore testing.

See [Decision 0006](decisions/0006-local-json-persistence.md) for the storage choice and trade-offs.
