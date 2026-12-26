# Reference data

The domain assembly embeds its reference-data JSON files so the taxonomy and starter catalog are available without filesystem paths or network access.

## Versions

- `Data/muscle-taxonomy.v1.json` declares taxonomy version `1.0.0`.
- `Data/exercise-catalog.v0.1.json` declares dataset version `0.1.0`.
- A curated mapping's domain revision is the exercise dataset version used to load it.

When changing a taxonomy or catalog, create a new versioned data file and update the loader's selected file. Do not silently rewrite an existing version: plans using older curated defaults must be able to identify the revision they were created against. User overrides remain separate from shared curated data.

## Adding or reviewing an exercise

1. Give the movement a stable, lowercase kebab-case ID and a searchable display name.
2. Specify the movement variant (equipment, grip, angle, stance, range, or other relevant setup).
3. Add a concise rationale describing why each listed muscle is included.
4. Record provenance, reviewer, and an ISO date in `revisionDate`.
5. Mark the review status explicitly. Entries marked `provisional` are draft planning estimates and must not be presented as reviewed or measured activation.
6. Validate every contribution against the current taxonomy. Values are independent estimates in `0.00–1.00`, not shares of a fixed total; use no more than two decimal places.
7. If there is not enough basis to propose a mapping, keep the exercise in the catalog with an empty contribution list and `reviewStatus: unmapped`. Never infer missing values from its name or category.

The initial catalog is intentionally small. Its mapped entries are provisional qualitative estimates requiring a named reviewer before release as reviewed defaults. They are not prescriptions, measured physiological activation, or guarantees of stimulus. Exercise execution, anatomy, technique, and context affect actual stimulus.

## Runtime loading

Use `MuscleCatalog.All` for the versioned taxonomy and `ExerciseCatalog.Load()` to load and validate the embedded starter catalog. Loading validates duplicate IDs, known muscle references, contribution bounds and precision, and required per-entry metadata.
