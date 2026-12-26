# 0002: Add exercise contributions and cap muscle coverage

- **Status:** Accepted
- **Date:** 2026-12-26

## Context

A session can contain several exercises that contribute to the same muscle. The optimizer needs a simple, predictable way to combine those contributions and determine whether that muscle's daily goal has been met.

## Decision

For each muscle in a session, add the contributions from all exercises in that session and cap the result at `1.0`:

\[
\text{Coverage}(m) = \min\left(1.0, \sum_{e \in \text{SessionExercises}} \text{Contribution}(e,m)\right)
\]

For example, contributions of `0.6`, `0.3`, and `0.4` produce `1.0` coverage after applying the cap.

## Consequences and limitations

- The calculation is intentionally simple, transparent, and easy to explain.
- Contributions remain independent per muscle; they are not normalized across an exercise's muscles.
- Coverage is calculated per session/day. Contributions from separate training days are not added together by this rule.
- The model assumes contributions are additive. Real training stimulus can overlap and is more complex, so these values remain planning estimates rather than precise physiological measurements.
