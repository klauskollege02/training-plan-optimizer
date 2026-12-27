# 0005: Original local-network deployment proposal

- **Status:** Superseded
- **Date:** 2026-12-26
- **Superseded:** 2026-12-27

## Context

At the time this decision was written, the intended home for the running application was a self-managed k3s cluster on the user's home network. The proposal distinguished publishing a container image to a registry from exposing the running application publicly.

## Original decision

The original proposal was to keep the deployed application local-network-only, use the existing home k3s cluster, publish versioned OCI images through GitHub Actions to GHCR, and have the cluster retrieve those images. It also proposed private package visibility and narrowly scoped image-pull credentials.

## Current state

The application is now intentionally available on the public internet at [https://gym.michaelkaesdorf.com/](https://gym.michaelkaesdorf.com/). GitHub Actions builds and publishes the container image after changes reach `main`; the existing deployment setup automatically picks up the published image.

The original LAN-only exposure requirement is no longer current. See [the deployment model](../deployment.md) for the current delivery flow.

## Historical notes

The original proposal's distinction between image-registry visibility and application reachability remains useful background: publishing an image and exposing a running service are separate concerns. The exact runtime configuration and deployment automation are maintained outside this repository.
