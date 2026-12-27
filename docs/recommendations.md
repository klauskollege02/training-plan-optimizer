# Complementary exercise recommendation strategy

Recommendations are calculated for one immutable session snapshot. The engine receives the session, its matching `SessionCoverageResult`, and catalog candidates. It does not add or remove exercises.

## Greedy marginal-coverage strategy

1. Start with each muscle's remaining gap from the supplied coverage result.
2. Exclude exercises already present in the session and candidates with no contribution mappings.
3. For each remaining candidate, calculate its marginal gain as the sum of its contributions clipped to the current remaining gap for each muscle:
   `gain(candidate) = sum(min(candidate contribution, current muscle gap))`.
4. Select the candidate with the greatest positive marginal gain. Break equal-gain ties by ascending ordinal exercise ID, independent of input/catalog order.
5. Explain each selected contribution with the muscle, the applied estimated contribution, and the gap before and after that selection. Update only the local remaining-gap calculation.
6. Repeat with the remaining candidates until no candidate improves coverage or no candidates remain.

This produces a deterministic greedy sequence, not a claim of globally optimal set cover. Marginal gain is measured in summed per-muscle planning-coverage units; it is not measured physiological activation. A final recommendation is clipped to the remaining gap, so it never claims to add more coverage than is available.

The result is a derived snapshot. Applying a suggestion remains an explicit user action in a future application workflow.
