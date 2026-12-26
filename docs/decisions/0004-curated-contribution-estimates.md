# 0004: Curate and validate exercise muscle-contribution estimates

- **Status:** Accepted
- **Date:** 2026-12-26

## Context

The optimizer needs consistent exercise-to-muscle mappings before it can calculate coverage or recommend complementary movements. These values are useful planning inputs, but they are not direct measurements of muscle activation. The MVP must make their origin and uncertainty visible rather than imply scientific precision.

## Decision

### Source and ownership

- Ship the initial exercise library with a small, centrally curated set of default mappings.
- Curators own and review the shipped defaults. Each default mapping must have a short rationale describing the movement variation and why the listed muscles receive the chosen relative contribution.
- Use established exercise descriptions and anatomy/training references as qualitative inputs; do not present any single source, EMG result, or coach's opinion as a precise conversion to a daily training-goal percentage.
- Users may override contribution values for their own exercise-library entries. An override is private to that user's entry and must be visibly distinguished from the curated default. It must not silently change the shared defaults or other users' mappings.
- Do not accept anonymous/community-submitted values as canonical defaults in the MVP.

### Meaning and presentation

A contribution is an estimated fraction of one muscle's daily planning goal supplied by one exercise occurrence, before session aggregation. It is independent for each muscle and is not a percentage of the exercise's total effort.

Present values as **estimated coverage contribution**, with a brief explanation that exercise execution, individual anatomy, technique, and training context can change the actual stimulus. Avoid labels such as measured activation or guaranteed stimulus. Keep the existing additive per-session aggregation and 1.0 cap from [Decision 0002](0002-additive-muscle-coverage.md).

### Validation

- Store a finite numeric value from 0.00 through 1.00, inclusive.
- Accept at most two decimal places. Reject rather than silently clamp out-of-range values or round excess precision on write.
- Each muscle may appear at most once in an exercise's contribution list. Reject duplicate muscle associations instead of summing them.
- Every referenced muscle must exist in the current muscle taxonomy.
- An exercise with no contribution entries is valid but explicitly **unmapped**. It contributes zero to all muscles and must be marked as unmapped in the library and excluded from recommendation scoring until mapped.
- Do not infer missing contributions from exercise names, categories, or similar movements.

### Review and updates

Review curated mappings when the exercise definition, muscle taxonomy, or supporting rationale changes, and during MVP dataset review before release. Record the movement variant, rationale, reviewer, and revision date with each curated mapping set. When a default changes, preserve a dataset version so existing plans can be recalculated transparently; user overrides remain separate and are not overwritten. The MVP does not need a public voting or contribution workflow.

## Illustrative fixture data

The following deliberately small values are examples for tests and discussion, **not authoritative exercise prescriptions or evidence-based activation measurements**.

| Exercise | Muscle | Contribution |
|---|---|---:|
| Barbell bench press | Chest | 0.80 |
| Barbell bench press | Triceps | 0.45 |
| Barbell bench press | Front deltoids | 0.35 |
| Lat pulldown | Lats | 0.80 |
| Lat pulldown | Biceps | 0.40 |
| Lat pulldown | Upper back | 0.25 |
| Goblet squat | Quadriceps | 0.65 |
| Goblet squat | Glutes | 0.50 |
| Goblet squat | Adductors | 0.20 |

These fixture values exercise independent, non-normalized contributions across multiple muscles. They should not be used as the production library without curator review and rationale.

## Consequences

The initial library remains coherent and explainable, while personal overrides let users adapt estimates without corrupting shared data. Explicit unmapped status prevents unknown exercises from appearing to cover muscles they have not been mapped to. The policy intentionally favors transparent estimates over false precision.
