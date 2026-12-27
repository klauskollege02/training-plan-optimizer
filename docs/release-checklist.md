# Automated release evidence

Use this checklist to record what GitHub Actions validated and published. This checklist does not require access to the running application or production environment.

## Record the build

- Source commit SHA: `[full 40-character SHA]`
- GitHub Actions run: `[workflow run URL]`
- Application informational version from the build: `[version output]`
- Published immutable image, when the push-to-`main` publication job succeeds: `ghcr.io/klauskollege02/training-plan-optimizer:sha-[full-40-character-SHA]`

## Automated checks

- [ ] Domain tests passed.
- [ ] Browser workflow and accessibility tests passed.
- [ ] Container image build passed.
- [ ] Built-image container smoke test passed.
- [ ] For a push to `main`, the GHCR publication job completed successfully.
- [ ] The workflow output identifies the source commit SHA and published immutable image tag.

Pull-request workflows validate the build but do not publish an image. Pushes to `main` publish the image to GHCR. Runtime rollout is handled by the existing deployment setup and is outside this repository's verification workflow.
