# Application API

The MVP API is rooted at `/api`. It is a single-user application: no account, public multi-tenant, or hosting-specific concepts are exposed. The JSON plan store remains the source of truth; coverage and recommendations are derived per request and are never persisted.

## Plans and sessions

| Method | Route | Purpose |
|---|---|---|
| GET | `/api/plans` | List plans |
| POST | `/api/plans` | Create a plan with `{ "name": "..." }` |
| GET | `/api/plans/{planId}` | Read a plan and its ordered sessions |
| PUT | `/api/plans/{planId}` | Rename a plan with `{ "name": "..." }` |
| DELETE | `/api/plans/{planId}` | Delete a plan |
| POST | `/api/plans/{planId}/sessions` | Add a session with `{ "name": "..." }` |
| PUT | `/api/plans/{planId}/sessions/{sessionId}` | Rename a session |
| PUT | `/api/plans/{planId}/sessions/order` | Reorder sessions with `{ "sessionIds": ["...", "..."] }` |
| DELETE | `/api/plans/{planId}/sessions/{sessionId}` | Remove a session and its selections |

Session reordering requires every current session ID exactly once. Exercise selections are unique within one session; the same catalog exercise can be selected in different sessions.

## Exercise library and analysis

| Method | Route | Purpose |
|---|---|---|
| GET | `/api/catalog?search=...` | Browse or search curated exercises |
| GET | `/api/catalog?muscleId=...` | Find mapped exercises that contribute to one taxonomy muscle |
| GET | `/api/catalog/{exerciseId}` | Inspect an exercise and its contribution mapping |
| POST | `/api/plans/{planId}/sessions/{sessionId}/exercises/{exerciseId}` | Add a catalog exercise to a session |
| DELETE | `/api/plans/{planId}/sessions/{sessionId}/exercises/{exerciseId}` | Remove a selection |
| GET | `/api/plans/{planId}/sessions/{sessionId}/coverage` | Calculate coverage for exactly one session |
| GET | `/api/plans/{planId}/sessions/{sessionId}/recommendations` | Rank complementary catalog exercises for exactly one session |

The catalog muscle filter returns only mapped exercises with a contribution to the requested stable muscle ID. An unknown ID or a muscle without mapped choices returns an empty list; unmapped entries are never promoted to muscle-specific matches.\n\nCoverage returns every tracked muscle, its estimated coverage, remaining gap, and `Uncovered`, `Partial`, or `Covered` status. It separately lists unmapped selected exercises. An empty session therefore returns zero coverage for every muscle; an unmapped exercise remains distinguishable from a mapped exercise with explicit zero contributions.

Recommendation responses include rank, marginal gain, and each applied contribution with the gap before and after the recommendation. Recommendations are suggestions only: the API never adds them automatically. Adding one requires the same explicit exercise-selection POST used for library choices.

## Backup and restore

| Method | Route | Purpose |
|---|---|---|
| GET | `/api/backup` | Download the complete current plan store as `training-plan-backup.json` |
| PUT | `/api/backup` | Validate and atomically replace the current plan store from a JSON backup |

Both backup routes require `Authorization: Bearer <BackupKey>`. Configure a long random secret using the `BackupKey` application setting (environment variable `BackupKey`); when it is missing, backup access is disabled. Compare the secret out of band and never commit it to the repository. Use HTTPS. The web editor exposes these endpoints through its **Backup and restore** panel; the key is sent only in the Authorization header for the active request and is not stored by the UI. Restore requires a separate user confirmation because it replaces the complete plan collection.

Backups use the store's JSON document format and include its `schemaVersion`, plans, ordered sessions, exercise selections, and user mapping overrides. Restore accepts only the currently supported schema version; it does not silently migrate an older backup or accept a newer one. A malformed, empty, unsupported, or invalid backup returns `400 Bad Request` and leaves the existing store unchanged. A successful restore replaces the complete plan collection.

Treat backups as sensitive user data. Download them over a trusted connection and store them somewhere separate from the application volume. Restore is intended for a single application instance; do not run concurrent instances against the same data directory.

## Error behavior

- `400 Bad Request`: missing/blank names or an invalid session ordering.
- `404 Not Found`: unknown plan, session, or catalog exercise.
- `409 Conflict`: attempting to select an exercise already present in that session.
- `500 Internal Server Error`: persisted plan data cannot be read or validated.

No endpoint accepts sets, repetitions, load, effort, recovery, or performance-tracking fields. Contribution values are planning estimates, not measured activation. See [core user workflows](user-workflows.md), [domain model](domain-model.md), and [recommendation strategy](recommendations.md).
