# Core user workflows

This document specifies the MVP workflows for analyzing an existing strength-training plan. It deliberately excludes set, repetition, load, effort, fatigue, and recovery tracking.

## 1. Work in one training workspace

1. On first use, the optimizer initializes a default plan ("My training plan") with a first session ("Session 1") and opens it directly. No plan naming or setup action is required.
2. On later visits, the optimizer opens the first existing plan in stored order and its first session. This deterministic choice is the active workspace; the normal interface does not offer plan switching.
3. The user adds or renames sessions and switches between them using the primary session navigation. Existing multi-plan data is preserved: no plan is deleted, merged, or rewritten, and the multi-plan persistence/API contracts remain available for backward compatibility. Legacy plans after the first remain stored but are not exposed in the primary interface.
4. Removing a session removes its exercise selections from that plan. It does not delete the corresponding exercises from the shared exercise library.
5. The user selects a session from the primary session navigation to inspect or edit it.

## 2. Build a session

1. The selected session's exercise list is the primary working surface. It shows the exercise count, each selected exercise's mapped contributions, and a quiet unmapped label when no contribution estimate exists.
2. When the session is empty, the user gets a direct **Find your first exercise** action that moves focus to the library search.
3. The exercise library follows the selected list. Search filters by exercise name; a no-results state explains what happened and offers a one-action **Clear search** recovery.
4. The user adds an exercise from the library. Its action changes to a disabled **Added** state, and the selected list updates with its contribution details.
5. The user can remove an exercise from the session without deleting it from the library.
6. The same exercise may be selected in different sessions, but only once in a given session. The MVP has no sets or volume field, so duplicate entries in one session would misleadingly inflate additive coverage.

## 3. Analyze muscle coverage

1. The user selects a session and requests or views its coverage analysis.
2. Coverage is calculated for that session/day only: sum each selected exercise's contribution for each muscle and cap the result at 1.0, as defined in Decision 0002.
3. The user sees the result on front and back muscular-body views, with an accessible textual status/value for each tracked muscle.
4. The user can switch to another session and inspect that session independently. Contributions from separate sessions/days are not combined into a weekly or plan-wide score.
5. Uncovered and partially covered muscles are visible as gaps for the recommendation workflow.

## 4. Review complementary recommendations

1. From a session's coverage view, the user opens recommendations for that session.
2. Recommendations target muscles with remaining coverage gaps in that session.
3. Each suggested exercise explains which uncovered or partially covered muscles it contributes to and the estimated contribution.
4. The user can inspect a suggestion and choose to add it to the session; recommendations do not silently modify the plan.
5. The user can re-run or revisit analysis after editing the session.

The deterministic greedy ranking strategy and candidate-selection details are specified in [Recommendation strategy](recommendations.md). Each selected candidate explains the remaining gap it addresses; recommendations are derived only and do not mutate the session.

## Edge-case behavior

| Situation | Expected MVP behavior |
|---|---|
| No plan exists | Automatically create a default plan and first empty session, then open the usable workspace. If initialization fails, show a clear retry action and do not leave the user at a dead end. |
| Plan exists but has no sessions | Show an empty state prompting the user to add a session. No session analysis is available. |
| Session contains no exercises | Show zero coverage for every tracked muscle and identify all as uncovered. Offer the user a path to add exercises; recommendations may be shown only if a usable exercise library exists. |
| Same exercise is added twice to one session | Prevent the duplicate selection and explain that the exercise is already in the session. This avoids accidental double-counting when no set/volume data exists. |
| Same exercise is used in different sessions | Allow it. Each session is analyzed independently. |
| Exercise has no muscle mappings | It may remain visible in the library and in a session, but contributes zero coverage and is marked as not yet mapped. Do not infer muscle contributions. |
| A tracked muscle has no contributions in a session | Report 0.0 coverage / uncovered. It remains eligible as a recommendation gap. |
| A muscle has partial contributions | Report the summed value below 1.0 and the remaining gap; cap values at 1.0. |
| Exercise mapping changes | Recalculate affected session analyses from the current mapping; do not retain stale derived coverage. |
| Session is removed | Remove its selections and analysis from the plan; preserve library exercise definitions. |

## Interaction and data principles

- The selected session is the analysis boundary in the MVP. There is no cross-session accumulation.
- A zero-contribution mapping is not equivalent to a missing mapping: zero is an explicit value; missing means the exercise has not been mapped.
- Empty and unmapped states must be distinguishable from loading or error states.
- The optimizer explains estimates and gaps. It does not tell users how many sets or repetitions to perform or prescribe load, effort, or recovery.
- Analysis and recommendations must not silently add, remove, or rewrite exercises.


## 5. Back up and restore plan data

1. Open the collapsed **Data & backup** disclosure below the training workspace, then choose the backup action you need. The disclosure is keyboard accessible and closed by default so maintenance controls do not compete with session work.
2. Enter the deployment's configured BackupKey and choose **Download backup**. The key is used only for that request and is cleared from the field afterward.
3. Store the downloaded JSON file somewhere separate from the application's persistent data volume.
4. To restore, choose the backup JSON file, enter the BackupKey, and choose **Restore selected backup**.
5. Read and accept the confirmation that restoring replaces every plan currently stored in the application. Cancelling leaves the current plans unchanged.
6. After a successful restore, reload the page to view the restored plans.

The backup controls do not save the BackupKey in browser storage. Backup and restore remain unavailable unless the deployment has configured the BackupKey. Restore accepts only a valid backup schema supported by the running application; a rejected backup leaves existing data unchanged.
