using TrainingPlanOptimizer.Domain;
using Xunit;

namespace TrainingPlanOptimizer.Domain.Tests;

public sealed class ReferenceDataCatalogTests
{
    [Fact]
    public void Muscle_taxonomy_loads_from_a_versioned_dataset()
    {
        Assert.Equal("1.0.0", MuscleCatalog.Version);
        Assert.Equal(19, MuscleCatalog.All.Count);
        Assert.Equal(MuscleCatalog.All.Count, MuscleCatalog.All.Select(m => m.Id).Distinct().Count());
        Assert.Contains(MuscleCatalog.All, muscle => muscle.Id.Value == "upper-chest" && muscle.Group == "Chest");
        Assert.Contains(MuscleCatalog.All, muscle => muscle.Id.Value == "calves" && muscle.Group == "Legs");
    }

    [Fact]
    public void Expanded_exercise_catalog_loads_searchable_entries_with_required_review_metadata()
    {
        var catalog = ExerciseCatalog.Load();

        Assert.Equal("0.2.0", catalog.DatasetVersion);
        Assert.Equal(25, catalog.Entries.Count);
        Assert.False(string.IsNullOrWhiteSpace(catalog.Notice));

        foreach (var entry in catalog.Entries)
        {
            Assert.False(string.IsNullOrWhiteSpace(entry.Id));
            Assert.False(string.IsNullOrWhiteSpace(entry.Name));
            Assert.False(string.IsNullOrWhiteSpace(entry.MovementVariant));
            Assert.False(string.IsNullOrWhiteSpace(entry.Rationale));
            Assert.False(string.IsNullOrWhiteSpace(entry.Provenance));
            Assert.False(string.IsNullOrWhiteSpace(entry.Reviewer));
            Assert.NotEqual(default, entry.RevisionDate);
            Assert.False(string.IsNullOrWhiteSpace(entry.ReviewStatus));

            foreach (var contribution in entry.Exercise.Mapping.Contributions)
            {
                Assert.True(MuscleCatalog.Contains(contribution.MuscleId));
                Assert.InRange(contribution.Value, 0m, 1m);
                Assert.Equal(contribution.Value, decimal.Round(contribution.Value, 2));
            }
        }
    }

    [Theory]
    [InlineData("machine-chest-press-seated", "upper-chest", "lower-chest")]
    [InlineData("pull-up-pronated", "lats", "biceps")]
    [InlineData("assisted-pull-up-pronated", "lats", "upper-back")]
    [InlineData("chin-up-supinated", "lats", "biceps")]
    [InlineData("leg-press", "quadriceps", "glutes")]
    [InlineData("standing-calf-raise", "calves", "calves")]
    public void Requested_and_representative_movements_have_expected_mappings(
        string exerciseId, string firstMuscle, string secondMuscle)
    {
        var entry = Assert.Single(ExerciseCatalog.Load().Entries.Where(item => item.Id == exerciseId));

        Assert.Equal("provisional", entry.ReviewStatus);
        Assert.Contains(entry.Exercise.Mapping.Contributions, item => item.MuscleId.Value == firstMuscle);
        Assert.Contains(entry.Exercise.Mapping.Contributions, item => item.MuscleId.Value == secondMuscle);
    }

    [Fact]
    public void Expanded_catalog_includes_entries_across_all_existing_muscle_groups()
    {
        var mappedMuscles = ExerciseCatalog.Load().Entries
            .SelectMany(entry => entry.Exercise.Mapping.Contributions)
            .Select(contribution => contribution.MuscleId)
            .ToHashSet();

        Assert.All(MuscleCatalog.All, muscle => Assert.Contains(muscle.Id, mappedMuscles));
    }

    [Fact]
    public void Mapped_entries_are_explicitly_provisional_until_reviewed()
    {
        var mapped = ExerciseCatalog.Load().Entries.Where(entry => entry.Exercise.IsMapped).ToArray();

        Assert.NotEmpty(mapped);
        Assert.All(mapped, entry => Assert.Equal("provisional", entry.ReviewStatus));
    }

    [Fact]
    public void Unmapped_catalog_entries_remain_unmapped_instead_of_inferred()
    {
        var entry = Assert.Single(ExerciseCatalog.Load().Entries.Where(entry => entry.Id == "goblet-squat-unmapped"));

        Assert.Equal("unmapped", entry.ReviewStatus);
        Assert.False(entry.Exercise.IsMapped);
        Assert.Empty(entry.Exercise.Mapping.Contributions);
    }

    [Fact]
    public void Catalog_lookup_is_case_insensitive()
    {
        var entry = ExerciseCatalog.Load().FindById("BARBELL-BENCH-PRESS-FLAT");

        Assert.NotNull(entry);
        Assert.Equal("barbell-bench-press-flat", entry.Id);
    }
}
