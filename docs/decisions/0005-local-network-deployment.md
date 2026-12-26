# 0005: Keep the application local-network-only

- **Status:** Accepted
- **Date:** 2026-12-26

## Context

The intended home for the running application is a self-managed k3s cluster on the user's home network. A container image may be stored in an external registry for convenient delivery, but that registry is not the application runtime and must not make the application publicly reachable.

## Decision

- The deployed application is for use on the trusted home network only. Do not provide a public internet-facing application endpoint as part of the project.
- Target Kubernetes distribution is the existing home k3s cluster.
- Use a CI pipeline to build, test, and publish versioned OCI container images. GitHub Container Registry (GHCR) is the preferred initial registry, subject to confirming repository/package visibility and access requirements.
- Prefer immutable image references (for example, commit-SHA tags, with human-readable release tags where useful) so a deployment can be traced to source.
- The cluster pulls the published image. Start with an explicit, controlled deployment update; image-watching automation or GitOps can be considered later. CI should not need cluster-admin credentials merely to publish an image.
- Keep registry credentials out of source control and container images. If the package is private, use a narrowly scoped, read-only image-pull credential in Kubernetes; CI receives only the permissions needed to publish packages.
- Keep ingress and firewall configuration restricted to the home network. Do not create public ingress, public DNS exposure, or router port-forwarding as a default deployment step.

## Important distinction

Publishing an image to a container registry is separate from exposing a running service. A private or public registry setting controls who can download the image; it does not determine who can connect to the application. The application must remain LAN-only regardless of registry choice.

## Deferred details

Choose the exact ingress controller, LAN hostname/DNS, TLS arrangement, persistent storage, backup policy, image retention, and update automation when the deployment work is scheduled. Confirm whether GHCR packages should be private. Do not assume the app can depend on public cloud services at runtime without a separate product decision.

## Consequences

The app can be built reproducibly outside the cluster and pulled by k3s without making the application itself public. Deployment automation can evolve independently from the application build pipeline, while the LAN-only boundary remains a requirement.