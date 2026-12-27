namespace TrainingPlanOptimizer.Domain;

public sealed record RecommendationContribution(
    MuscleDefinition Muscle,
    decimal EstimatedContribution,
    decimal RemainingGapBefore,
    decimal RemainingGapAfter);

public sealed record ExerciseRecommendation(
    int Rank,
    ExerciseCatalogEntry Candidate,
    decimal MarginalCoverageGain,
    IReadOnlyList<RecommendationContribution> Contributions);

public sealed class SessionRecommendationResult
{
    public string SessionId { get; }
    public string SessionName { get; }
    public IReadOnlyList<ExerciseRecommendation> Recommendations { get; }

    internal SessionRecommendationResult(
        string sessionId,
        string sessionName,
        IReadOnlyList<ExerciseRecommendation> recommendations)
    {
        SessionId = sessionId;
        SessionName = sessionName;
        Recommendations = recommendations;
    }
}

/// <summary>
/// Ranks a compact, deterministic sequence of complementary exercises for one session.
/// Recommendations are derived snapshots and never mutate the supplied session.
/// </summary>
public static class ExerciseRecommendationEngine
{
    public static SessionRecommendationResult Recommend(
        TrainingSession session,
        SessionCoverageResult coverage,
        IEnumerable<ExerciseCatalogEntry> candidates)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(coverage);
        ArgumentNullException.ThrowIfNull(candidates);

        if (!string.Equals(session.Id, coverage.SessionId, StringComparison.Ordinal))
            throw new ArgumentException("Coverage must belong to the supplied session.", nameof(coverage));

        var remainingGaps = coverage.Muscles.ToDictionary(
            item => item.Muscle.Id,
            item => item.RemainingGap);
        var musclesById = coverage.Muscles.ToDictionary(
            item => item.Muscle.Id,
            item => item.Muscle);

        var selectedIds = session.Exercises
            .Select(exercise => exercise.Id)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var remainingCandidates = candidates
            .Where(candidate => candidate is not null)
            .Where(candidate => candidate.Exercise.IsMapped)
            .Where(candidate => !selectedIds.Contains(candidate.Id))
            .OrderBy(candidate => candidate.Id, StringComparer.Ordinal)
            .ToList();

        var recommendations = new List<ExerciseRecommendation>();

        while (remainingCandidates.Count > 0)
        {
            ExerciseCatalogEntry? bestCandidate = null;
            List<RecommendationContribution>? bestContributions = null;
            decimal bestGain = 0m;

            foreach (var candidate in remainingCandidates)
            {
                var contributions = new List<RecommendationContribution>();
                var gain = 0m;

                foreach (var contribution in candidate.Exercise.Mapping.Contributions
                             .OrderBy(item => item.MuscleId.Value, StringComparer.Ordinal))
                {
                    if (!remainingGaps.TryGetValue(contribution.MuscleId, out var gap) || gap <= 0m)
                        continue;

                    var applied = Math.Min(contribution.Value, gap);
                    if (applied <= 0m)
                        continue;

                    contributions.Add(new RecommendationContribution(
                        musclesById[contribution.MuscleId],
                        applied,
                        gap,
                        gap - applied));
                    gain += applied;
                }

                if (gain <= 0m)
                    continue;

                if (gain > bestGain ||
                    (gain == bestGain && bestCandidate is not null &&
                     string.Compare(candidate.Id, bestCandidate.Id, StringComparison.Ordinal) < 0) ||
                    bestCandidate is null)
                {
                    bestCandidate = candidate;
                    bestContributions = contributions;
                    bestGain = gain;
                }
            }

            if (bestCandidate is null || bestContributions is null || bestGain <= 0m)
                break;

            recommendations.Add(new ExerciseRecommendation(
                recommendations.Count + 1,
                bestCandidate,
                bestGain,
                Array.AsReadOnly(bestContributions.ToArray())));

            foreach (var contribution in bestContributions)
                remainingGaps[contribution.Muscle.Id] = contribution.RemainingGapAfter;

            remainingCandidates.Remove(bestCandidate);
        }

        return new SessionRecommendationResult(
            session.Id,
            session.Name,
            Array.AsReadOnly(recommendations.ToArray()));
    }
}
