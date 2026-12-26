# Training Plan Optimizer

A strength and hypertrophy tool that analyzes the muscle distribution of an existing training plan and suggests efficient exercises to address gaps.

## Project docs

- [Product overview](docs/product.md)
- [Domain model](docs/domain-model.md)
- [Core user workflows](docs/user-workflows.md)
- [Deployment model and GHCR image](docs/deployment.md)
- [Decision records](docs/decisions/)

## Sample application

A minimal ASP.NET Core container is provided under `src/TrainingPlanOptimizer.Web`. GitHub Actions builds it for pull requests and publishes a commit-SHA-tagged image to GHCR after changes are pushed to `main`. See [Deployment model](docs/deployment.md) for the image reference, private-package requirement, and local-network-only constraints.

## Guiding principle

Stay focused: identify muscle-coverage gaps and recommend the smallest useful set of complementary exercises. Training volume, repetitions, load, intensity of effort, and recovery remain the user's responsibility.
