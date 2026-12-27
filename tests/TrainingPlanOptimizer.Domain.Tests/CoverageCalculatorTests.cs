using TrainingPlanOptimizer.Domain;
using Xunit;

namespace TrainingPlanOptimizer.Domain.Tests;

public sealed class CoverageCalculatorTests
{
    private static Exercise Mapped(string id, params MuscleContribution[] contributions)
        => new(id, id, new ExerciseMapping(MappingSource.CuratedDefault, contributions, "1.0"));

    private static Exercise Unmapped(string id)
        => new(id, id, ExerciseMapping.Unmapped());

    private static MuscleCoverage For(SessionCoverageResult result, string muscleId)
        => Assert.Single(result.Muscles.Where(item => item.Muscle.Id.Value == muscleId));

    [Fact]
    public void Empty_session_returns_zero_coverage_for_every_taxonomy_muscle()
    {
        var result = CoverageCalculator.Calculate(new TrainingSession("empty", "Empty"));

        Assert.Equal("empty", result.SessionId);
        Assert.Equal("Empty", result.SessionName);
        Assert.Equal(MuscleCatalog.All.Count, result.Muscles.Count);
        Assert.All(result.Muscles, item =>
        {
            Assert.Equal(0m, item.Coverage);
            Assert.Equal(1m, item.RemainingGap);
            Assert.Equal(MuscleCoverageStatus.Uncovered, item.Status);
        });
        Assert.Empty(result.UnmappedExerciseIds);
    }

    [Fact]
    public void Unmapped_exercise_contributes_nothing_and_is_reported_separately()
    {
        var result = CoverageCalculator.Calculate(
            new TrainingSession("day-a", "Day A", [Unmapped("unknown-movement")]));

        Assert.Equal(new[] { "unknown-movement" }, result.UnmappedExerciseIds);
        Assert.All(result.Muscles, item => Assert.Equal(0m, item.Coverage));
    }

    [Fact]
    public void Explicit_zero_is_mapped_but_leaves_the_muscle_uncovered()
    {
        var result = CoverageCalculator.Calculate(new TrainingSession("a", "A",
            [Mapped("zero-row", new MuscleContribution(new("lats"), 0m))]));

        Assert.Empty(result.UnmappedExerciseIds);
        Assert.Equal(MuscleCoverageStatus.Uncovered, For(result, "lats").Status);
        Assert.Equal(0m, For(result, "lats").Coverage);
    }

    [Fact]
    public void Partial_contributions_report_the_remaining_gap()
    {
        var result = CoverageCalculator.Calculate(new TrainingSession("a", "A",
            [Mapped("row", new MuscleContribution(new("lats"), 0.35m))]));

        var lats = For(result, "lats");
        Assert.Equal(0.35m, lats.Coverage);
        Assert.Equal(0.65m, lats.RemainingGap);
        Assert.Equal(MuscleCoverageStatus.Partial, lats.Status);
    }

    [Fact]
    public void Exact_full_contribution_is_covered_with_no_remaining_gap()
    {
        var result = CoverageCalculator.Calculate(new TrainingSession("a", "A",
            [Mapped("pulldown", new MuscleContribution(new("lats"), 1m))]));

        var lats = For(result, "lats");
        Assert.Equal(1m, lats.Coverage);
        Assert.Equal(0m, lats.RemainingGap);
        Assert.Equal(MuscleCoverageStatus.Covered, lats.Status);
    }

    [Fact]
    public void Contributions_are_added_then_capped_at_one()
    {
        var result = CoverageCalculator.Calculate(new TrainingSession("a", "A",
        [
            Mapped("row", new MuscleContribution(new("lats"), 0.6m)),
            Mapped("pulldown", new MuscleContribution(new("lats"), 0.3m)),
            Mapped("pullover", new MuscleContribution(new("lats"), 0.4m))
        ]));

        Assert.Equal(1m, For(result, "lats").Coverage);
        Assert.Equal(0m, For(result, "lats").RemainingGap);
        Assert.Equal(MuscleCoverageStatus.Covered, For(result, "lats").Status);
    }

    [Fact]
    public void Compound_exercise_contributes_independently_to_multiple_muscles()
    {
        var result = CoverageCalculator.Calculate(new TrainingSession("a", "A",
            [Mapped("bench", new MuscleContribution(new("upper-chest"), 0.7m),
                new MuscleContribution(new("triceps"), 0.4m))]));

        Assert.Equal(0.7m, For(result, "upper-chest").Coverage);
        Assert.Equal(0.4m, For(result, "triceps").Coverage);
        Assert.Equal(0m, For(result, "lats").Coverage);
    }

    [Fact]
    public void Separate_sessions_are_calculated_independently()
    {
        var first = new TrainingSession("a", "A",
            [Mapped("row-a", new MuscleContribution(new("lats"), 0.6m))]);
        var second = new TrainingSession("b", "B",
            [Mapped("row-b", new MuscleContribution(new("lats"), 0.3m))]);

        Assert.Equal(0.6m, For(CoverageCalculator.Calculate(first), "lats").Coverage);
        Assert.Equal(0.3m, For(CoverageCalculator.Calculate(second), "lats").Coverage);
    }

    [Fact]
    public void Results_follow_taxonomy_order_and_are_repeatable()
    {
        var session = new TrainingSession("a", "A",
            [Mapped("bench", new MuscleContribution(new("triceps"), 0.2m))]);

        var first = CoverageCalculator.Calculate(session);
        var second = CoverageCalculator.Calculate(session);

        Assert.Equal(MuscleCatalog.All.Select(m => m.Id), first.Muscles.Select(m => m.Muscle.Id));
        Assert.Equal(first.Muscles, second.Muscles);
        Assert.Equal(first.UnmappedExerciseIds, second.UnmappedExerciseIds);
    }

    [Fact]
    public void Null_session_is_rejected()
    {
        Assert.Throws<ArgumentNullException>(() => CoverageCalculator.Calculate(null!));
    }
}
