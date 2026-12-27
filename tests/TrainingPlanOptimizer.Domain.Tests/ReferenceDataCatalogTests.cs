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
    public void Exercise_catalog_loads_searchable_entries_with_required_review_metadata()
    {
        var catalog = ExerciseCatalog.Load();

        Assert.Equal("0.1.0", catalog.DatasetVersion);
        Assert.Equal(5, catalog.Entries.Count);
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

    [Fact]
    public void Mapped_entries_are_explicitly_provisional_until_reviewed()
    {
        var catalog = ExerciseCatalog.Load();
        var mapped = catalog.Entries.Where(entry => entry.Exercise.IsMapped).ToArray();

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
