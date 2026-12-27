namespace TrainingPlanOptimizer.Domain;

public enum MuscleCoverageStatus
{
    Uncovered,
    Partial,
    Covered
}

public sealed record MuscleCoverage(
    MuscleDefinition Muscle,
    decimal Coverage,
    decimal RemainingGap,
    MuscleCoverageStatus Status);

public sealed class SessionCoverageResult
{
    public string SessionId { get; }
    public string SessionName { get; }
    public IReadOnlyList<MuscleCoverage> Muscles { get; }
    public IReadOnlyList<string> UnmappedExerciseIds { get; }

    internal SessionCoverageResult(
        string sessionId,
        string sessionName,
        IReadOnlyList<MuscleCoverage> muscles,
        IReadOnlyList<string> unmappedExerciseIds)
    {
        SessionId = sessionId;
        SessionName = sessionName;
        Muscles = muscles;
        UnmappedExerciseIds = unmappedExerciseIds;
    }
}

/// <summary>
/// Calculates additive muscle coverage for one training session. Contributions are
/// summed independently per muscle and capped at 1.0; sessions are never combined.
/// </summary>
public static class CoverageCalculator
{
    public static SessionCoverageResult Calculate(TrainingSession session)
    {
        ArgumentNullException.ThrowIfNull(session);

        var totals = MuscleCatalog.All.ToDictionary(muscle => muscle.Id, _ => 0m);
        var unmappedExerciseIds = new List<string>();

        foreach (var exercise in session.Exercises)
        {
            if (!exercise.IsMapped)
            {
                unmappedExerciseIds.Add(exercise.Id);
                continue;
            }

            foreach (var contribution in exercise.Mapping.Contributions)
                totals[contribution.MuscleId] += contribution.Value;
        }

        var muscles = MuscleCatalog.All.Select(muscle =>
        {
            var coverage = Math.Min(1m, totals[muscle.Id]);
            var remainingGap = 1m - coverage;
            var status = coverage switch
            {
                0m => MuscleCoverageStatus.Uncovered,
                1m => MuscleCoverageStatus.Covered,
                _ => MuscleCoverageStatus.Partial
            };

            return new MuscleCoverage(muscle, coverage, remainingGap, status);
        }).ToArray();

        return new SessionCoverageResult(
            session.Id,
            session.Name,
            Array.AsReadOnly(muscles),
            Array.AsReadOnly(unmappedExerciseIds.ToArray()));
    }
}
