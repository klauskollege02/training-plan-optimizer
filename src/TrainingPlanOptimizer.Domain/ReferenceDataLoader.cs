using System.Reflection;
using System.Text.Json;

namespace TrainingPlanOptimizer.Domain;

internal sealed class MuscleTaxonomyData
{
    public string Version { get; init; } = string.Empty;
    public List<MuscleDefinitionData> Muscles { get; init; } = [];
}

internal sealed class MuscleDefinitionData
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Group { get; init; } = string.Empty;
}

internal sealed class ExerciseDatasetData
{
    public string DatasetVersion { get; init; } = string.Empty;
    public string Notice { get; init; } = string.Empty;
    public List<ExerciseEntryData> Exercises { get; init; } = [];
}

internal sealed class ExerciseEntryData
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string MovementVariant { get; init; } = string.Empty;
    public string Rationale { get; init; } = string.Empty;
    public string Provenance { get; init; } = string.Empty;
    public string Reviewer { get; init; } = string.Empty;
    public DateOnly RevisionDate { get; init; }
    public string ReviewStatus { get; init; } = string.Empty;
    public List<ContributionData> Contributions { get; init; } = [];
}

internal sealed class ContributionData
{
    public string MuscleId { get; init; } = string.Empty;
    public decimal Value { get; init; }
}

internal static class ReferenceDataLoader
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    internal static MuscleTaxonomyData LoadMuscleTaxonomy()
    {
        var data = ReadEmbeddedJson<MuscleTaxonomyData>("muscle-taxonomy.v1.json");
        if (string.IsNullOrWhiteSpace(data.Version) || data.Muscles.Count == 0)
            throw new InvalidDataException("The muscle taxonomy must have a version and at least one muscle.");

        var definitions = data.Muscles.Select(item =>
        {
            if (string.IsNullOrWhiteSpace(item.Name) || string.IsNullOrWhiteSpace(item.Group))
                throw new InvalidDataException("Every muscle requires a display name and group.");
            return new MuscleDefinition(new MuscleId(item.Id), item.Name.Trim(), item.Group.Trim());
        }).ToArray();

        if (definitions.Select(item => item.Id).Distinct().Count() != definitions.Length)
            throw new InvalidDataException("The muscle taxonomy contains duplicate identifiers.");

        return new MuscleTaxonomyData
        {
            Version = data.Version.Trim(),
            Muscles = definitions.Select(item => new MuscleDefinitionData
            {
                Id = item.Id.Value, Name = item.Name, Group = item.Group
            }).ToList()
        };
    }

    internal static ExerciseDatasetData LoadExerciseDataset()
        => ReadEmbeddedJson<ExerciseDatasetData>("exercise-catalog.v0.1.json");

    private static T ReadEmbeddedJson<T>(string fileName)
    {
        var assembly = typeof(ReferenceDataLoader).Assembly;
        var resourceName = assembly.GetManifestResourceNames()
            .SingleOrDefault(name => name.EndsWith(fileName, StringComparison.Ordinal));

        if (resourceName is null)
            throw new InvalidOperationException($"Embedded reference data '{fileName}' was not found.");

        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Embedded reference data '{fileName}' could not be opened.");

        return JsonSerializer.Deserialize<T>(stream, JsonOptions)
            ?? throw new InvalidDataException($"Embedded reference data '{fileName}' is empty or invalid.");
    }
}
