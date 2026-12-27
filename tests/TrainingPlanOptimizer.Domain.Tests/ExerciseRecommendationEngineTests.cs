using TrainingPlanOptimizer.Domain;
using Xunit;

namespace TrainingPlanOptimizer.Domain.Tests;

public sealed class ExerciseRecommendationEngineTests
{
    private static ExerciseCatalogEntry Entry(string id, params MuscleContribution[] contributions)
    {
        var mapping = new ExerciseMapping(MappingSource.CuratedDefault, contributions, "fixture-1");
        var exercise = new Exercise(id, id, mapping);
        return new ExerciseCatalogEntry(
            id, id, "Test movement variant", "Test rationale", "Test provenance",
            "Test reviewer", new DateOnly(2026, 12, 27), "provisional", exercise);
    }

    private static ExerciseCatalogEntry UnmappedEntry(string id)
    {
        var exercise = new Exercise(id, id, ExerciseMapping.Unmapped());
        return new ExerciseCatalogEntry(
            id, id, "Unmapped movement", "No mapping supplied", "Catalog identity only",
            "Test reviewer", new DateOnly(2026, 12, 27), "unmapped", exercise);
    }

    private static Exercise Mapped(string id, params MuscleContribution[] contributions)
        => Entry(id, contributions).Exercise;

    private static decimal Coverage(SessionCoverageResult result, string muscleId)
        => Assert.Single(result.Muscles.Where(item => item.Muscle.Id.Value == muscleId)).Coverage;

    [Fact]
    public void No_gaps_returns_no_recommendations()
    {
        var exercises = MuscleCatalog.All.Select((muscle, index) =>
            Mapped($"full-{index:D2}", new MuscleContribution(muscle.Id, 1m))).ToArray();
        var session = new TrainingSession("full", "Full", exercises);
        var coverage = CoverageCalculator.Calculate(session);

        var result = ExerciseRecommendationEngine.Recommend(
            session, coverage, [Entry("extra", new MuscleContribution(new("lats"), 1m))]);

        Assert.Empty(result.Recommendations);
    }

    [Fact]
    public void No_eligible_candidates_returns_empty_result()
    {
        var session = new TrainingSession("empty", "Empty");
        var coverage = CoverageCalculator.Calculate(session);

        var result = ExerciseRecommendationEngine.Recommend(
            session, coverage, [UnmappedEntry("unknown")]);

        Assert.Empty(result.Recommendations);
    }

    [Fact]
    public void Greedy_selection_prefers_candidate_with_greatest_marginal_gain()
    {
        var session = new TrainingSession("day", "Day",
            [Mapped("existing", new MuscleContribution(new("lats"), 0.5m))]);
        var coverage = CoverageCalculator.Calculate(session);

        var result = ExerciseRecommendationEngine.Recommend(session, coverage,
        [
            Entry("lats-only", new MuscleContribution(new("lats"), 0.8m)),
            Entry("row", new MuscleContribution(new("lats"), 0.4m),
                new MuscleContribution(new("biceps"), 0.4m))
        ]);

        Assert.Equal(new[] { "row", "lats-only" },
            result.Recommendations.Select(item => item.Candidate.Id));
        Assert.Equal(0.8m, result.Recommendations[0].MarginalCoverageGain);
        Assert.Equal(0.1m, result.Recommendations[1].MarginalCoverageGain);
        Assert.Equal(0.1m, result.Recommendations[1].Contributions[0].EstimatedContribution);
    }

    [Fact]
    public void Multi_muscle_candidate_explains_each_gap_it_addresses()
    {
        var session = new TrainingSession("day", "Day");
        var coverage = CoverageCalculator.Calculate(session);

        var result = ExerciseRecommendationEngine.Recommend(session, coverage,
        [
            Entry("compound", new MuscleContribution(new("lats"), 0.3m),
                new MuscleContribution(new("biceps"), 0.4m))
        ]);

        var recommendation = Assert.Single(result.Recommendations);
        Assert.Equal(0.7m, recommendation.MarginalCoverageGain);
        Assert.Equal(new[] { "biceps", "lats" },
            recommendation.Contributions.Select(item => item.Muscle.Id.Value));
        Assert.Equal(new[] { 0.4m, 0.3m },
            recommendation.Contributions.Select(item => item.EstimatedContribution));
    }

    [Fact]
    public void Already_selected_and_unmapped_exercises_are_excluded()
    {
        var session = new TrainingSession("day", "Day",
            [Mapped("already-added", new MuscleContribution(new("lats"), 0.1m))]);
        var coverage = CoverageCalculator.Calculate(session);

        var result = ExerciseRecommendationEngine.Recommend(session, coverage,
        [
            Entry("already-added", new MuscleContribution(new("lats"), 1m)),
            UnmappedEntry("not-mapped"),
            Entry("eligible", new MuscleContribution(new("biceps"), 0.2m))
        ]);

        Assert.Equal(new[] { "eligible" }, result.Recommendations.Select(item => item.Candidate.Id));
    }

    [Fact]
    public void Equal_scores_use_ordinal_exercise_id_tie_breaking()
    {
        var session = new TrainingSession("day", "Day");
        var coverage = CoverageCalculator.Calculate(session);

        var result = ExerciseRecommendationEngine.Recommend(session, coverage,
        [
            Entry("zeta", new MuscleContribution(new("lats"), 0.5m)),
            Entry("alpha", new MuscleContribution(new("lats"), 0.5m))
        ]);

        Assert.Equal(new[] { "alpha", "zeta" },
            result.Recommendations.Select(item => item.Candidate.Id));
        Assert.Equal(new[] { 1, 2 }, result.Recommendations.Select(item => item.Rank));
    }

    [Fact]
    public void Final_recommendation_is_capped_to_remaining_partial_gap()
    {
        var session = new TrainingSession("day", "Day",
            [Mapped("starter", new MuscleContribution(new("lats"), 0.75m))]);
        var coverage = CoverageCalculator.Calculate(session);

        var result = ExerciseRecommendationEngine.Recommend(session, coverage,
        [
            Entry("pulldown", new MuscleContribution(new("lats"), 0.8m))
        ]);

        var recommendation = Assert.Single(result.Recommendations);
        var explanation = Assert.Single(recommendation.Contributions);
        Assert.Equal(0.25m, recommendation.MarginalCoverageGain);
        Assert.Equal(0.25m, explanation.EstimatedContribution);
        Assert.Equal(0.25m, explanation.RemainingGapBefore);
        Assert.Equal(0m, explanation.RemainingGapAfter);
    }

    [Fact]
    public void Recommendations_do_not_mutate_the_session()
    {
        var selected = Mapped("selected", new MuscleContribution(new("lats"), 0.2m));
        var session = new TrainingSession("day", "Day", [selected]);
        var originalExercises = session.Exercises.ToArray();
        var coverage = CoverageCalculator.Calculate(session);

        _ = ExerciseRecommendationEngine.Recommend(session, coverage,
            [Entry("suggested", new MuscleContribution(new("biceps"), 0.4m))]);

        Assert.Equal(originalExercises, session.Exercises);
        Assert.Single(session.Exercises);
    }

    [Fact]
    public void Coverage_for_a_different_session_is_rejected()
    {
        var session = new TrainingSession("one", "One");
        var otherCoverage = CoverageCalculator.Calculate(new TrainingSession("two", "Two"));

        Assert.Throws<ArgumentException>(() =>
            ExerciseRecommendationEngine.Recommend(session, otherCoverage, []));
    }
}
