using TrainingPlanOptimizer.Domain;
using Xunit;

namespace TrainingPlanOptimizer.Domain.Tests;

public sealed class DomainModelTests
{
    private static Exercise ExerciseWith(params MuscleContribution[] contributions)
        => new("bench-press", "Bench press",
            new ExerciseMapping(MappingSource.CuratedDefault, contributions, "1.0"));

    [Fact]
    public void Session_rejects_duplicate_exercise_ids_case_insensitively()
    {
        var first = ExerciseWith(new MuscleContribution(new MuscleId("upper-chest"), 0.5m));
        var duplicate = new Exercise("BENCH-PRESS", "Another label",
            new ExerciseMapping(MappingSource.UserOverride, []));

        Assert.Throws<ArgumentException>(() => new TrainingSession("a", "A", [first, duplicate]));
        Assert.Throws<ArgumentException>(() => new TrainingSession("a", "A").AddExercise(first).AddExercise(duplicate));
    }

    [Fact]
    public void Mapping_rejects_duplicate_muscles()
    {
        Assert.Throws<ArgumentException>(() => ExerciseWith(
            new MuscleContribution(new MuscleId("lats"), 0.2m), new MuscleContribution(new MuscleId("lats"), 0.4m)));
    }

    [Fact]
    public void Contribution_rejects_unknown_muscle()
    {
        Assert.Throws<ArgumentException>(() => new MuscleContribution(new("unknown-muscle"), 0.5m));
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(1.01)]
    public void Contribution_rejects_values_outside_zero_to_one(double value)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new MuscleContribution(new("lats"), (decimal)value));
    }

    [Fact]
    public void Double_factory_rejects_non_finite_values()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => MuscleContribution.FromDouble(new("lats"), double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => MuscleContribution.FromDouble(new("lats"), double.PositiveInfinity));
        Assert.Throws<ArgumentOutOfRangeException>(() => MuscleContribution.FromDouble(new("lats"), double.NegativeInfinity));
    }

    [Fact]
    public void Contribution_rejects_more_than_two_decimal_places()
    {
        Assert.Throws<ArgumentException>(
            () => new MuscleContribution(new("lats"), 0.123m));
    }

    [Fact]
    public void Explicit_zero_is_mapped_and_preserved()
    {
        var exercise = ExerciseWith(new MuscleContribution(new MuscleId("lats"), 0m));

        Assert.True(exercise.IsMapped);
        Assert.Single(exercise.Mapping.Contributions);
        Assert.Equal(0m, exercise.Mapping.Contributions[0].Value);
    }

    [Fact]
    public void Empty_mapping_is_valid_but_unmapped()
    {
        var exercise = new Exercise("unknown", "Unmapped movement",
            ExerciseMapping.Unmapped());

        Assert.False(exercise.IsMapped);
        Assert.Empty(exercise.Mapping.Contributions);
    }

    [Fact]
    public void Curated_mapping_requires_revision()
    {
        Assert.Throws<ArgumentException>(
            () => new ExerciseMapping(MappingSource.CuratedDefault, []));
        var userMapping = new ExerciseMapping(MappingSource.UserOverride, []);
        Assert.Null(userMapping.Revision);
    }

    [Fact]
    public void Plan_rejects_duplicate_session_ids()
    {
        var first = new TrainingSession("day-a", "Day A");
        var duplicate = new TrainingSession("DAY-A", "Another Day");
        Assert.Throws<ArgumentException>(() => new TrainingPlan("plan", "Plan", [first, duplicate]));
    }

    [Fact]
    public void Session_add_and_remove_return_new_session_without_mutating_original()
    {
        var session = new TrainingSession("day-a", "Day A");
        var exercise = ExerciseWith(new MuscleContribution(new MuscleId("upper-chest"), 0.25m));

        var updated = session.AddExercise(exercise);
        var removed = updated.RemoveExercise(exercise.Id);

        Assert.Empty(session.Exercises);
        Assert.Single(updated.Exercises);
        Assert.Empty(removed.Exercises);
    }
}
