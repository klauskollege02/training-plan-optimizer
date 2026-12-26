# Codex handover: Training Plan Optimizer on home k3s

**Audience:** Codex agent operating in or alongside the home k3s environment  
**Repository:** https://github.com/klauskollege02/training-plan-optimizer  
**Handover date:** 2026-12-26

## Mission and current stage

The intended runtime is the owner's existing, self-managed k3s cluster on their home network. The application must remain reachable **only from that home network**. This document transfers project and image-build context to an agent; it is not authorization to deploy, change cluster state, create credentials, or alter network exposure.

The repository currently contains a minimal ASP.NET Core sample and a GitHub Actions workflow that builds and publishes its OCI image to GHCR. The image has been published successfully, but the application has **not** been verified running in a container or deployed to k3s.

## Non-negotiable security and network boundaries

- Keep the running application private to the home LAN.
- Do not create public ingress, internet-facing endpoints, public DNS exposure, router port-forwarding, or firewall rules that expose the service.
- Do not make the application or its network endpoint publicly reachable, even if the GitHub repository or image registry is public.
- Do not change GHCR package visibility to Public. Its current visibility has not been independently verified; check it in GitHub package settings before relying on private-package assumptions.
- Do not create, print, commit, or place credentials in manifests, source files, container images, logs, or this handover.
- Do not create Kubernetes secrets, service accounts, namespaces, Deployments, Services, Ingresses, or other resources; do not run mutating cluster commands; and do not deploy until the owner explicitly authorizes that work.
- Do not configure CI with cluster credentials or give CI cluster-admin access. The current workflow only builds and publishes images.
- Treat changes to network exposure, authentication, secrets, registry visibility, or cluster access as approval-required security decisions. Stop and ask rather than infer consent.

Read-only inspection is not permission to change cluster state. If access or authorization is unclear, stop and report what is needed.

## Application facts

- Project: `src/TrainingPlanOptimizer.Web/TrainingPlanOptimizer.Web.csproj`
- Framework: .NET 10 / ASP.NET Core.
- Container recipe: `src/TrainingPlanOptimizer.Web/Dockerfile`
- Runtime listens on container port `8080`.
- The Dockerfile uses a multi-stage SDK/runtime build and runs as the non-root `$APP_UID` user.
- `GET /` returns a small JSON sample status response.
- `GET /health` is the health-check endpoint.
- This is a placeholder web app, not the finished training-plan optimizer. Do not invent application features, persistence, authentication, or readiness guarantees that are not implemented.

## Published image and CI status

The following image was successfully built and pushed by the post-merge GitHub Actions workflow:

```text
ghcr.io/klauskollege02/training-plan-optimizer:sha-09e2d4df1ab87baf4df9e5017dfeb5f8d6c7c893
```

- Source merge commit: `09e2d4df1ab87baf4df9e5017dfeb5f8d6c7c893`.
- Successful post-merge Actions run: `52013644495` (build and GHCR publish jobs succeeded).
- Workflow: `.github/workflows/container.yml`.
- Current build platform: `linux/amd64`. Do not assume an ARM image is available.
- GHCR package page: https://github.com/klauskollege02/training-plan-optimizer/pkgs/container/training-plan-optimizer
- A successful CI build/push is not proof that a node can pull the image or that the container starts and serves requests.
- No successful `docker pull`, runtime smoke test, or k3s deployment is recorded here.
- Package visibility is **unverified**. Confirm it before deciding whether an image pull secret is required.

The workflow builds without publishing on pull requests. Pushes to `main` and pushed `v*` tags publish to GHCR using the repository-scoped `GITHUB_TOKEN` with `packages: write`. Release tags use SemVer aliases; deployments should pin an exact release version or immutable full commit-SHA tag, not a moving major/minor alias.

## Deployment prerequisites to resolve only after authorization

Before proposing a deployment, establish and report:

1. Which k3s node architectures are in use. The currently published image is `linux/amd64`; confirm compatibility rather than assuming it.
2. The intended namespace and existing cluster conventions. Do not create either without approval.
3. Whether the GHCR package is Private or Public. Never change it to Public. If it is Private, the owner must arrange an appropriately scoped, read-only package-pull credential through an approved secret-management path.
4. The intended LAN-only access path (for example, existing internal ingress or a ClusterIP plus an approved LAN access mechanism). Ingress controller, LAN DNS/hostname, and TLS approach are not yet decided.
5. Resource requests/limits, probes, persistence, backup needs, and update/rollback procedure. The sample currently has no application data store or persistence requirement.
6. Whether the owner wants a one-time controlled deployment or a later GitOps workflow. Neither is configured by the current CI pipeline.

Do not guess at cluster-specific names, IPs, domains, storage classes, ingress classes, or secret names. Ask the owner when a choice affects their environment.

## Suggested validation sequence (after explicit deployment authorization)

Keep validation staged and report each result separately:

1. Inspect the repository's current `docs/deployment.md`, this handover, and the current workflow; verify the image tag still corresponds to the intended source revision.
2. Confirm image architecture and registry access. If private, use only the owner-provided pull secret; never request or expose its token value in chat or logs.
3. Validate proposed Kubernetes manifests before applying them. Check that the workload has no public ingress or external exposure and uses the approved namespace and image reference.
4. Obtain owner approval for the exact resources and network path before any mutating action.
5. Only then deploy using the approved process. Verify pod readiness, inspect events/logs without disclosing secrets, and test `/` and `/health` from an allowed LAN client.
6. Verify that access from outside the home network is not enabled. Do not attempt to expose the service as a test.
7. Record the deployed image digest/tag, namespace, resource names, validation results, and rollback reference in the deployment notes. Do not record credentials.

If any check would require crossing the LAN-only boundary or handling credentials in an unapproved way, stop and ask the owner.

## Repository references

- [Deployment guide](docs/deployment.md)
- [Local-network deployment decision (0005)](docs/decisions/0005-local-network-deployment.md)
- [Product overview](docs/product.md)
- [Container workflow](.github/workflows/container.yml)

## Handover status

**Ready for:** environment discovery and a deployment proposal, subject to the owner's authorization for any cluster access or changes.

**Not yet done:** package visibility verification, image pull from k3s, runtime smoke test, Kubernetes manifests/resources, deployment, LAN client test, ingress/DNS/TLS decisions, persistence/backup design.
