# Deployment model

## Live environment

The application is publicly available at **[https://gym.michaelkaesdorf.com/](https://gym.michaelkaesdorf.com/)**.

The application runs on the owner's existing k3s environment. GitHub Actions builds and publishes the container image after changes reach `main`, and the existing image-update setup picks up the published image. The delivery path is:

1. Implement and validate changes on a branch.
2. Open a PR and merge it to `main` when the repository's merge criteria are met.
3. GitHub Actions builds and publishes the image.
4. The existing image-update mechanism picks up the image; verify the live site after rollout.

A successful PR build only verifies the PR build. It does not mean the change has been published or is visible on the live site.

## Build and image publication

GitHub Actions uses `.github/workflows/container.yml`:

1. Pull requests targeting `main` build the container image but do not publish it.
2. Pushes to `main` build the image and publish it to GitHub Container Registry (GHCR). The app reports a development SemVer such as `0.1.0-dev.42+1a2b3c4` at `/`.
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
9. On pushes to `main`, the workflow also publishes a Docker-safe SemVer prerelease tag such as `0.1.0-dev.42`, a moving `dev` alias, and the immutable SHA tag. The prerelease tag deliberately omits SemVer build metadata (the app's informational version retains it), because Docker tags cannot contain `+`. The `dev` alias is convenient for manual pulls but is not a SemVer tag.
10. Flux image automation can consume the numeric SemVer tags directly. For a development-only Flux `ImagePolicy`, constrain the range to the current development line and explicitly include prereleases, for example:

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
        pattern: '^0\\.1\\.0-dev\\.(?P<run>[0-9]+)9. The GHCR package page is [ghcr.io/klauskollege02/training-plan-optimizer](https://github.com/klauskollege02/training-plan-optimizer/pkgs/container/training-plan-optimizer).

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

- `/` — a one-line plain-text response containing the application name and embedded informational version (for example, `Training Plan Optimizer v1.2.3`).
- `/health` — an HTTP health endpoint suitable for a container or Kubernetes probe.

The version is set at container build time from the Git tag for releases, or from a development SemVer plus the source commit for builds from `main`. The project file supplies `0.1.0` as the local-build fallback. The SDK's informational version also includes source revision metadata when available.

The container listens on port `8080`. It uses a multi-stage .NET 10 build and runs the published app as the non-root application user supplied by the official ASP.NET runtime image.

For a local smoke test from the repository root:

```sh
docker build -f src/TrainingPlanOptimizer.Web/Dockerfile -t training-plan-optimizer:local .
docker run --rm -p 127.0.0.1:8080:8080 training-plan-optimizer:local
```

Then check `http://127.0.0.1:8080/` and `http://127.0.0.1:8080/health`.

## Container image retrieval

The existing runtime environment retrieves the published image from GHCR. The package is private, so the runtime uses an image-pull credential with read access to the package. Credentials are maintained outside the repository.

The workflow builds and publishes images; rollout is handled by the existing deployment setup.

## Not decided yet

- Persistent data storage and backup/restore strategy.
- Image retention and release policy.
- Details of the existing ingress, DNS, TLS, and image-update setup.

See [Decision 0005](decisions/0005-local-network-deployment.md) for the original deployment decision and rationale; update that record if the deployment architecture decision changes.

        extract: '$run'
      policy:
        numerical:
          order: asc
    ```

    This filter uses the monotonically increasing GitHub Actions run number and selects the newest development build without accidentally selecting a stable release. For stable releases, use a separate `ImagePolicy` with a SemVer range such as `>=0.1.0` (which excludes prereleases). The Flux `ImageRepository` still needs registry credentials with read access to the private GHCR package. An `ImagePolicy` only selects a tag; Flux image automation or an image policy marker in the workload manifest must be configured to write the selected tag into the deployment. The actual cluster-side Flux objects are maintained in the deployment repository, not this application repository.
9. The GHCR package page is [ghcr.io/klauskollege02/training-plan-optimizer](https://github.com/klauskollege02/training-plan-optimizer/pkgs/container/training-plan-optimizer).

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

- `/` — a one-line plain-text response containing the application name and embedded informational version (for example, `Training Plan Optimizer v1.2.3`).
- `/health` — an HTTP health endpoint suitable for a container or Kubernetes probe.

The version is set at container build time from the Git tag for releases, or from a development SemVer plus the source commit for builds from `main`. The project file supplies `0.1.0` as the local-build fallback. The SDK's informational version also includes source revision metadata when available.

The container listens on port `8080`. It uses a multi-stage .NET 10 build and runs the published app as the non-root application user supplied by the official ASP.NET runtime image.

For a local smoke test from the repository root:

```sh
docker build -f src/TrainingPlanOptimizer.Web/Dockerfile -t training-plan-optimizer:local .
docker run --rm -p 127.0.0.1:8080:8080 training-plan-optimizer:local
```

Then check `http://127.0.0.1:8080/` and `http://127.0.0.1:8080/health`.

## Container image retrieval

The existing runtime environment retrieves the published image from GHCR. The package is private, so the runtime uses an image-pull credential with read access to the package. Credentials are maintained outside the repository.

The workflow builds and publishes images; rollout is handled by the existing deployment setup.

## Not decided yet

- Persistent data storage and backup/restore strategy.
- Image retention and release policy.
- Details of the existing ingress, DNS, TLS, and image-update setup.

See [Decision 0005](decisions/0005-local-network-deployment.md) for the original deployment decision and rationale; update that record if the deployment architecture decision changes.
