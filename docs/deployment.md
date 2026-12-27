# Deployment model

## Live environment

The application is publicly available at **[https://gym.michaelkaesdorf.com/](https://gym.michaelkaesdorf.com/)**.

The application runs on the owner's existing k3s environment. GitHub Actions builds and publishes the container image after changes reach `main`, and the existing image-update setup picks up the published image. The delivery path is:

1. Implement and validate changes on a branch.
2. Open a PR and merge it to `main` when the repository's merge criteria are met.
3. GitHub Actions builds and publishes the image. The existing image-update mechanism handles rollout.

A successful pull-request build validates the candidate but does not publish an image. A successful push-to-main publication workflow confirms that the image was published to GHCR.

## Build and image publication

GitHub Actions uses `.github/workflows/container.yml`:

1. Pull requests targeting `main` build the container image but do not publish it.
2. Pushes to `main` build the image and publish it to GitHub Container Registry (GHCR). The app reports a development SemVer such as `0.1.0-dev.42+1a2b3c4` from `/version`.
3. Pushing a valid SemVer Git tag in the form `vMAJOR.MINOR.PATCH` (for example, `v1.2.3`) also builds and publishes the image. Create release tags from the commit you intend to release, normally a commit already on `main`. The app reports that release version (for example, `1.2.3`).
4. Release tags may include valid SemVer prerelease or build metadata suffixes. The workflow rejects malformed `v*` tags rather than publishing them as releases.
5. The workflow uses the repository-scoped `GITHUB_TOKEN` with `packages: write`; no personal access token or repository secret is required for publication.
6. Every published image receives a full source commit SHA tag. The image reference is:

   `ghcr.io/klauskollege02/training-plan-optimizer:sha-<full-commit-sha>`

   Replace the placeholder with the SHA from the successful Actions run/commit. This tag identifies the exact source revision.
7. A SemVer tag such as `v1.2.3` publishes these version tags:
   - `v1.2.3` — exact release tag.
   - `1.2.3` — exact version without the prefix.
   - `1.2` — latest patch release in that minor line.
   - `1` — latest release in that major line.

   The major/minor aliases move as newer compatible releases are published. Use the exact `1.2.3` tag for deployments and rollbacks; avoid floating aliases in manifests.
8. The workflow currently targets `linux/amd64`.
9. On pushes to `main`, the workflow also publishes a Docker-safe SemVer prerelease tag such as `0.1.0-dev.42`, a moving `dev` alias, and the immutable SHA tag. The prerelease tag omits SemVer build metadata (the app's informational version retains it), because Docker tags cannot contain `+`. The `dev` alias is useful for manual pulls but is not a SemVer tag.
10. Flux image automation can consume the numeric SemVer tags. For a development-only Flux `ImagePolicy`, filter the current development tag format and sort by the extracted Actions run number:

    ```yaml
    apiVersion: image.toolkit.fluxcd.io/v1
    kind: ImagePolicy
    metadata:
      name: training-plan-optimizer-dev
      namespace: flux-system
    spec:
      imageRepositoryRef:
        name: training-plan-optimizer
      filterTags:
        pattern: '^0\.1\.0-dev\.(?P<run>[0-9]+)$'
        extract: '$run'
      policy:
        numerical:
          order: asc
    ```

    Update the version pattern when the app's development version line changes. For stable releases, use a separate `ImagePolicy` with a SemVer range such as `>=0.1.0`, which excludes prereleases. The Flux `ImageRepository` needs registry credentials with read access to the private GHCR package. An `ImagePolicy` selects a tag; Flux image automation (or an image-policy marker in the workload manifest) must also be configured to write that tag into the deployment. The cluster-side Flux objects are maintained in the deployment repository, not this application repository.
11. The GHCR package page is [ghcr.io/klauskollege02/training-plan-optimizer](https://github.com/klauskollege02/training-plan-optimizer/pkgs/container/training-plan-optimizer).

To publish a release after merging changes to `main`:

```sh
git checkout main
git pull --ff-only
git tag -a v1.2.3 -m "Release v1.2.3"
git push origin v1.2.3
```

Replace `1.2.3` with the intended version. Follow SemVer: increment PATCH for backwards-compatible fixes, MINOR for backwards-compatible functionality, and MAJOR for incompatible changes. The project starts at `0.1.0`; while the major version is zero, the public API is considered unstable. Do not move or reuse an existing release tag.

The GitHub repository is public, but that does not require the container package or running application to be public. The GHCR package is intended to remain **Private**. Package visibility is a registry setting, separate from repository visibility.

## Sample application

The initial ASP.NET Core sample lives in `src/TrainingPlanOptimizer.Web`. It exposes:

- `/` — the interactive plan editor and same-origin API client.
- `/health` — an HTTP health endpoint suitable for a container or Kubernetes probe.
- `/version` — JSON containing the embedded informational application version.

The version is set at container build time from the Git tag for releases, or from a development SemVer plus the source commit for builds from `main`. The project file supplies `0.1.0` as the local-build fallback. The SDK's informational version also includes source revision metadata when available.

The container listens on port `8080`. It uses a multi-stage .NET 10 build and runs the published app as the non-root application user supplied by the official ASP.NET runtime image.

For a local container smoke test from the repository root:

```sh
docker build -f src/TrainingPlanOptimizer.Web/Dockerfile -t training-plan-optimizer:local .
bash scripts/container-smoke-test.sh training-plan-optimizer:local
```

The smoke test starts the built image on an ephemeral localhost port with an isolated writable data directory. It verifies `/health`, `/version`, the interactive editor at `/`, and a representative same-origin API flow that creates a plan and session, adds a catalog exercise, and reads non-zero session coverage. It removes the container and temporary data on success or failure. The GitHub Actions container workflow runs this test against the image it just built for both pull requests and pushes to `main`; it does not use production secrets or contact the live deployment.

## Persistent application data

The application registers a local JSON plan store. By default it writes `plans.json` under the current user's local application-data directory (in the container, the runtime user's home data directory). Set the `DataDirectory` application configuration key (for example, environment variable `DataDirectory=/var/lib/training-plan-optimizer`) to select a durable location, and mount that directory from persistent local storage in the runtime environment. Without a persistent mount, container replacement may discard plans.

The store uses a versioned document, sequential schema migrations, serialized in-process writes, and temporary-file replacement. Curated catalog revisions are stored as references; user mapping overrides are stored separately and do not modify curated defaults. The initial implementation is intended for one application instance and a small single-user dataset.

### Backup and restore

The web editor includes a **Backup and restore** panel. Enter the configured BackupKey to download a JSON backup or restore a selected JSON file. The browser sends the key only in the request's Authorization header and clears the password field after each operation; it does not persist the key. Restore requires explicit confirmation that the complete plan collection will be replaced. The panel reports authorization and validation failures without exposing the key. Keep a separate backup before restoring, and reload the editor after a successful restore.

For scripted or recovery workflows, the API can still be used directly:

Set a long, randomly generated `BackupKey` application setting (environment variable `BackupKey`) in the deployment's secret manager. The backup endpoints are disabled unless this secret is configured, and require it as a bearer token. Do not put the key in this repository or in shell history.

Download a backup over HTTPS and save it outside the application's persistent volume:

```sh
curl --fail --silent --show-error \
  -H "Authorization: Bearer $BACKUP_KEY" \
  https://gym.michaelkaesdorf.com/api/backup \
  --output training-plan-backup.json
```

Before restoring, keep a separate copy of the current backup. Restore replaces the entire plan collection, so first verify the target instance and the backup file:

```sh
curl --fail --silent --show-error \
  -X PUT \
  -H "Authorization: Bearer $BACKUP_KEY" \
  -H "Content-Type: application/json" \
  --data-binary @training-plan-backup.json \
  https://gym.michaelkaesdorf.com/api/backup
```

A restore is accepted only when the JSON document declares the currently supported schema version and every plan passes validation. Validation completes before atomic file replacement; invalid, empty, or unsupported backups leave the existing file untouched. Restore does not perform schema migrations. To restore an older backup, first open it with the matching application version and create a fresh backup.

Use a weekly backup cadence and take an additional backup before application upgrades or manual data changes. After restore, verify the plan list and representative sessions in the application. This is a single-user, single-instance store; do not run concurrent app instances against the same data directory.

## Container image retrieval

The existing runtime environment retrieves the published image from GHCR. The package is private, so the runtime uses an image-pull credential with read access to the package. Credentials are maintained outside the repository.

The workflow builds and publishes images; rollout is handled by the existing deployment setup. Use the [automated release evidence checklist](release-checklist.md) to record the CI run, source revision, build version, and immutable image reference. No live-site checks are part of this repository's release process.

## Not decided yet

- Image retention and release policy.
- Details of the existing ingress, DNS, TLS, and image-update setup.

See [Decision 0005](decisions/0005-local-network-deployment.md) for the original deployment decision and rationale; update that record if the deployment architecture decision changes.
