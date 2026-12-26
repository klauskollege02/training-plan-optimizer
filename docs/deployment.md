# Deployment model

## Intended environment

The application is intended to run only inside the user's home network, on an existing self-managed k3s cluster. It is not intended to be a public hosted service or an internet-facing application.

## Build and delivery flow

1. A CI pipeline checks out a source revision, runs the relevant quality checks, builds the application container image, and publishes it to a container registry.
2. GitHub Container Registry (GHCR) is the preferred first registry, pending confirmation of package visibility and access. The image should carry an immutable commit-SHA tag; release tags may be added for human use.
3. The k3s cluster pulls the selected image version and runs it within the home network.
4. Initially, deployment version changes are explicit and controlled. A later task may add GitOps or image-watching automation if it can be operated safely.

Publishing a container image is not the same as publishing the application. Registry access governs image downloads; LAN routing and ingress govern access to the running service.

## Network and security constraints

- No public ingress, public application endpoint, or router port-forwarding by default.
- Restrict service ingress to the home network using the chosen ingress and network/firewall configuration.
- Do not put credentials, tokens, or other secrets in the image or repository.
- Give CI only the package permissions required to publish images. Give k3s a read-only image-pull credential if the registry package is private.
- Do not give CI cluster-admin credentials just to build and publish an image.
- Treat runtime dependencies on external services as a separate decision; the desired deployment is local, and should not silently require a public hosted backend.

## Not decided yet

- Whether the GHCR package will be private or public (private is the safer starting assumption).
- Ingress controller, LAN DNS/hostname, and TLS approach.
- Persistent data storage and backup/restore strategy.
- Image retention and release policy.
- Whether deployment updates will be manual, GitOps-driven, or triggered by an image automation controller.

See [Decision 0005](decisions/0005-local-network-deployment.md) for the architectural decision and rationale.