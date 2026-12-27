# Domain model

This document describes the current conceptual model. Details marked as open are intentionally not settled yet.

## Core concepts

- **Training plan**: the user's collection of training sessions.
- **Session**: a named group of exercises.
- **Exercise**: a movement selected for a session.
- **Muscle**: a tracked muscle group in the optimizer.
- **Muscle contribution**: the exercise's independent contribution toward the daily training goal for a muscle.

## Exercise-to-muscle mapping

An exercise is associated with zero or more muscles. Each association has a numeric contribution value in the range 0.00–1.00, stored to at most two decimal places. A muscle may occur only once in an exercise's contribution list, and every referenced muscle must exist in the current taxonomy.

Conceptually:

```text
Exercise
  Id
  Name
  MappingSource (curated default or user override)
  MappingRevision (for curated defaults)
  MuscleContributions[]
    MuscleId
    Contribution
```

Values are independent per muscle and are not normalized across the muscles involved in an exercise. A compound exercise can contribute to multiple muscles at once. The initial library uses centrally curated defaults; users may override values on their own entries without changing shared defaults. See [Decision 0004](decisions/0004-curated-contribution-estimates.md) for ownership, validation, review, and presentation policy.

### Meaning of the value

A contribution is an estimate of the fraction of one muscle's daily planning goal supplied by one exercise occurrence. A muscle coverage value of 1.0 means that the user's defined training goal for that muscle for that day has been fully achieved. The target is independent for each muscle; it is not a share of a fixed total distributed across muscles.

For a given session/day, add the exercise contributions for each muscle and cap the total at 1.0. See [Decision 0002](decisions/0002-additive-muscle-coverage.md). Contributions from separate training days are not added together by this rule. These values are planning estimates, not measured physiological activation; execution, individual anatomy, technique, and context affect actual stimulus.

An exercise with no contribution entries is valid but **unmapped**. It contributes zero to all muscles, is visibly marked as unmapped, and is excluded from recommendation scoring until mapped. Missing entries are not inferred.

## Initial muscle taxonomy

The following practical training groups are a starting proposal, not a complete anatomical classification:

- **Chest**: upper chest, lower chest
- **Back**: lats, upper back, spinal erectors
- **Shoulders**: front deltoids, side deltoids, rear deltoids
- **Arms**: biceps, triceps, forearms
- **Core**: abs, obliques
- **Legs**: quadriceps, hamstrings, glutes, adductors, abductors, calves

Only split a muscle group when the distinction can change exercise recommendations or make the visualization more useful. Refine the taxonomy as needed.

## Explicitly out of scope

The model does not track sets, repetitions, weights, or effort intensity. Those are up to the person training.

## Per-session coverage calculation

`CoverageCalculator.Calculate(session)` returns one immutable snapshot for the supplied session. It emits one result per muscle in the active taxonomy, in taxonomy order, including muscles with no contributions. For each muscle it sums the selected exercises' independent contribution values and caps the total at 1.00. The remaining gap is `1.00 - coverage`; status is `Uncovered` at zero, `Partial` between zero and one, and `Covered` at one.

Exercises with an empty mapping contribute zero and are listed separately by exercise ID in `UnmappedExerciseIds`. An explicit zero-valued contribution remains a mapped entry and is not reported as unmapped. Each call analyzes only its supplied session; callers must request another result for another session. Results are derived and are not persisted or used to mutate the session.
