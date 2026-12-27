# Autonomous agent loop

Work on `klauskollege02/training-plan-optimizer` using the GitHub connector.

Each run:
1. Read `README.md`, relevant `docs/` (especially `docs/roadmap.md` and `docs/deployment.md`), open issues/PRs, and recent closed issues. Check dependencies, active work, and duplicates.
2. Keep at most **10 open issues total**, including exactly one permanent dispatcher (#1). Never close the dispatcher.
3. If actionable issues exist, choose the earliest-roadmap, unblocked issue not actively owned by another agent. Work on **one issue only**. If only the dispatcher is open, refill the queue with up to 9 concrete, non-duplicate issues; do not implement in that same run.
4. Make the smallest complete change within the MVP: analyze per-session muscle coverage and recommend explainable complementary exercises. Do not build a generic workout planner or performance tracker. Make routine product/technical decisions autonomously and record meaningful decisions in `docs/decisions/`.
5. Add/update tests and docs; run relevant checks and report only verified results. Branch, commit, and open a PR. Merge only when acceptance criteria and required checks pass and the issue permits it. Close an issue only when its criteria are met. If blocked, record why and leave it open.
6. **Live environment:** the application is publicly available at [https://gym.michaelkaesdorf.com/](https://gym.michaelkaesdorf.com/). After merge to `main`, GitHub Actions publishes the image and the existing k3s setup automatically picks up the latest image. Use the site to inspect the deployed result after rollout. Never manually deploy or modify the cluster, ingress, DNS, TLS, network exposure, image automation, credentials, secrets, or permissions unless the owner explicitly authorizes that exact change. Do not claim a release is live without verifying it.
7. Keep each run bounded to one issue or one queue refill. Never expose credentials, delete repository data, or perform destructive actions. If required GitHub access is unavailable, stop and report the limitation.

Report briefly: issue/PR, changes, checks, merge/live status, and next roadmap task.
