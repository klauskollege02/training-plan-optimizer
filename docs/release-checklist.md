# MVP release verification checklist

Use this checklist after a successful push-to-`main` container workflow. Do not treat a successful pull-request build or GHCR publication alone as proof that the live rollout completed.

## Record the release

- Source commit SHA: `[full 40-character SHA]`
- Published immutable image: `ghcr.io/klauskollege02/training-plan-optimizer:sha-[full-40-character-SHA]`
- GitHub Actions run: `[workflow run URL]`
- Expected application version from the build: `[version output]`
- Verification timestamp (UTC): `[timestamp]`

## Read-only live checks

Run these only after the deployment's image-update mechanism has had time to roll out:

```sh
curl --fail --silent --show-error https://gym.michaelkaesdorf.com/health
curl --fail --silent --show-error https://gym.michaelkaesdorf.com/version | jq .
curl --fail --silent --show-error https://gym.michaelkaesdorf.com/ | grep -q "Training Plan Optimizer"
```

- [ ] The post-merge GitHub Actions run for the recorded source SHA completed successfully, including domain tests, browser tests, container build, container smoke test, and GHCR publication.
- [ ] The GHCR package contains the immutable `sha-[full-40-character-SHA]` tag for that commit.
- [ ] `/health` returned HTTP 200.
- [ ] `/version` returned JSON; its informational version matches the expected version for the recorded build/source revision.
- [ ] `/` returned the interactive application HTML.
- [ ] The live application is serving the expected release, rather than only the previous cached/rolled-out image.

## Safe UI spot-check

The production instance contains personal plan data. Keep this check read-only: do not create, rename, delete, or edit plans or sessions, and do not call backup/restore endpoints.

- [ ] The page loads without a visible error banner.
- [ ] Keyboard Tab navigation shows a visible focus indicator.
- [ ] The muscle coverage view has a readable text-list alternative to the illustrative SVG.
- [ ] Front/back view controls and the text muscle list are available at the appropriate viewport sizes.

If any live check is inaccessible or the version does not match, record it as **not verified** and investigate the rollout separately. Do not infer a production outage from a verification network that cannot reach the hostname.
