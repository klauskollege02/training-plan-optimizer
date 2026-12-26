# Product overview

## Purpose

Help strength and hypertrophy trainees understand which muscles their existing plan covers, identify forgotten or insufficiently covered areas, and find efficient complementary exercises.

## Core workflow

1. Manually create training sessions.
2. Add exercises to each session.
3. Analyze muscle coverage across the plan.
4. Visualize coverage on front and back muscular-body views.
5. Recommend exercises or combinations that address uncovered muscles efficiently.

## MVP scope

- Manual creation and editing of sessions and exercises.
- An exercise library with muscle-contribution mappings.
- Muscle-coverage analysis and visualization.
- Complementary exercise recommendations that prioritize covering multiple gaps with fewer exercises.

## Non-goals for the MVP

- Tracking repetitions, sets, weights, or effort.
- Performance progression, fatigue, or recovery modelling.
- Nutrition, social features, wearable integrations, or an AI coach.
- Automatically generating a complete training plan from scratch.
- Operating the application as a public hosted service.

## Deployment constraint

The intended deployment is a self-managed k3s cluster on the user's home network. The running application must remain accessible only from that local network. CI may build and publish versioned container images to a registry (GHCR is the preferred initial option), which the cluster can pull; publishing an image does not make the application public. See [Deployment model](deployment.md) and [Decision 0005](decisions/0005-local-network-deployment.md).

## Product principle

The optimizer analyzes muscle distribution; it does not prescribe how the user performs or doses their training. Keep recommendations explainable: show which muscle gaps each suggested exercise addresses.