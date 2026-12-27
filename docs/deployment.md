# Deployment model

## Intended environment

The application is currently exposed to the public internet at **[https://gym.michaelkaesdorf.com/](https://gym.michaelkaesdorf.com/)**. This is the live environment future agents and reviewers can use to inspect the application after changes are merged.

The site is backed by the user's existing k3s cluster. GitHub Actions publishes the container image after changes reach `main`, and the cluster is configured to pick up the latest image automatically. Therefore, the normal delivery path is:

1. Implement and validate changes on a branch.
2. Open a PR and merge it to `main` when the repository's merge criteria are met.
3. GitHub Actions builds and publishes the image.
4. The existing k3s image-update mechanism picks up the new image; verify the live site after the rollout.

**Do not manually deploy or mutate the cluster.** The public endpoint and automatic image pickup are already configured by the owner. Agents must not change ingress, DNS, TLS, firewall/router rules, cluster resources, image-update automation, credentials, or production configuration unless the owner explicitly requests that specific change. Do not claim a change is live until the workflow and live application have been checked.

## Build and image publication

GitHub Actions uses `.github/workflows/container.yml`:

1. Pull requests targeting `main` build the container image but do not publish it.
2. Pushes to `main` build the image and publish it to GitHub Container Registry (GHCR).
3. Pushing a valid SemVer Git tag in the form `vMAJOR.MINOR.PATCH` (for example, `v1.2.3`) also builds and publishes the image. Create release tags from the commit you intend to release, normally a commit already on `main`.
4. The workflow uses the repository-scoped `GITHUB_TOKEN` with `packages: write`; no personal access token or repository secret is required for publication.
5. Every published image receives a full source commit SHA tag. The image reference is:

   `ghcr.io/klauskollege02/training-plan-optimizer:sha-<full-commit-sha>`

   Replace the placeholder with the SHA from the successful Actions run/commit. This tag identifies the exact source revision.
6. A SemVer tag such as `v1.2.3` publishes these version tags:

   - `v1.2.3` — exact release tag.
   - `1.2.3` — exact version without the prefix.
   - `1.2` — latest patch release in that minor line.
   - `1` — latest release in that major line.

   The major/minor aliases move as newer compatible releases are published. Use the exact `1.2.3` tag for deployments and rollbacks; avoid floating aliases in k3s manifests.
7. The workflow currently targets `linux/amd64`.
8. The GHCR package page is [ghcr.io/klauskollege02/training-plan-optimizer](https://github.com/klauskollege02/training-plan-optimizer/pkgs/container/training-plan-optimizer).

To publish a release after merging the changes to `main`:

```sh
git checkout main
git pull --ff-only
git tag -a v1.2.3 -m "Release v1.2.3"
git push origin v1.2.3
```

Replace `1.2.3` with the intended version. Follow SemVer: increment PATCH for backwards-compatible fixes, MINOR for backwards-compatible functionality, and MAJOR for incompatible changes. Do not move or reuse an existing release tag.

The GitHub repository is public, but that does not require the container package or running application to be public. Verify the package visibility in its GHCR package settings and keep it **Private**. Do not change package visibility to public. Package visibility is a registry setting, separate from repository visibility.

## Sample application

The initial ASP.NET Core sample lives in `src/TrainingPlanOptimizer.Web`. It exposes:

- `/` — a small JSON response confirming the sample application is running.
- `/health` — an HTTP health endpoint suitable for a container or Kubernetes probe.

The container listens on port `8080`. It uses a multi-stage .NET 10 build and runs the published app as the non-root application user supplied by the official ASP.NET runtime image.

For a local smoke test from the repository root:

```sh
docker build -f src/TrainingPlanOptimizer.Web/Dockerfile -t training-plan-optimizer:local .
docker run --rm -p 127.0.0.1:8080:8080 training-plan-optimizer:local
```

Then check `http://127.0.0.1:8080/` and `http://127.0.0.1:8080/health`. The loopback-only port binding is intentional; do not bind this sample to a public interface.

## k3s image retrieval

Once the package has been published and its private visibility verified:

- Use an exact version tag (for example, `ghcr.io/klauskollege02/training-plan-optimizer:1.2.3`) in the Kubernetes Deployment manifest. The SHA tag for the same build is also available for strict source-revision pinning.
- If the package is private, create a Kubernetes image pull secret in the application namespace using a read-only GitHub token with only the package read permission needed to pull the image. Reference it with `imagePullSecrets`.
- Do not put the token in Git, a Dockerfile, image layers, or workflow logs.
- The existing workload is intentionally internet-accessible at the public URL above. Do not create additional endpoints or change its exposure.

The workflow only builds and publishes an image. It does not connect to the home network, deploy to k3s, create Kubernetes resources, or expose the application.

## Network and security constraints

- No public ingress, public application endpoint, or router port-forwarding by default.
- Restrict service ingress to the home network using the chosen ingress and network/firewall configuration.
- Do not put credentials, tokens, or other secrets in the image or repository.
- Give CI only the package permissions required to publish images. Give k3s a read-only image-pull credential if the registry package is private.
- Do not give CI cluster-admin credentials just to build and publish an image.
- Treat runtime dependencies on external services as a separate decision; the desired deployment is local, and should not silently require a public hosted backend.

## Not decided yet

- Ingress controller, LAN DNS/hostname, and TLS approach.
- Persistent data storage and backup/restore strategy.
- Image retention and release policy.
- The exact k3s image-update mechanism and its rollout/health-check behavior (owner-managed; do not modify without explicit authorization).

See [Decision 0005](decisions/0005-local-network-deployment.md) for the architectural decision and rationale.
