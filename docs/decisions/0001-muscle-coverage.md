# 0001: Model muscle coverage independently

- **Status:** Accepted
- **Date:** 2026-12-26

## Context

The optimizer needs to identify neglected muscles and recommend efficient exercises. A primary/secondary label is too coarse, while normalizing involvement across all muscles in an exercise would make effective compound exercises appear weaker than they are.

## Decision

- Represent each exercise's contribution to each involved muscle as an independent value in the range `0.0–1.0`.
- Do not normalize these values across muscles. One exercise may contribute strongly to several muscles.
- Interpret `1.0` as the full training goal for that muscle for that day being achieved.
- Define each muscle's daily target independently of the targets for other muscles.
- Keep the optimizer focused on muscle distribution. Do not track sets, reps, load, or effort intensity.

## Consequences

The model supports compound exercises and gap-focused recommendations without forcing muscle contributions to sum to one. The values are planning estimates, not direct measurements of physiological activation.

The aggregation of multiple exercise contributions and the detailed calibration of contribution values require a separate decision before implementation.
