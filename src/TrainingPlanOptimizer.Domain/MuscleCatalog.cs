namespace TrainingPlanOptimizer.Domain;

public readonly record struct MuscleId
{
    public string Value { get; }

    public MuscleId(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException("A muscle identifier is required.", nameof(value));

        Value = value.Trim().ToLowerInvariant();
    }

    public override string ToString() => Value;
}

public sealed record MuscleDefinition(MuscleId Id, string Name, string Group);

public static class MuscleCatalog
{
    private static readonly MuscleTaxonomyData Data = ReferenceDataLoader.LoadMuscleTaxonomy();

    public static string Version => Data.Version;

    public static IReadOnlyList<MuscleDefinition> All { get; } = Array.AsReadOnly(
        Data.Muscles.Select(muscle =>
            new MuscleDefinition(new MuscleId(muscle.Id), muscle.Name, muscle.Group)).ToArray());

    private static readonly HashSet<MuscleId> KnownIds = All.Select(muscle => muscle.Id).ToHashSet();

    public static bool Contains(MuscleId id) => KnownIds.Contains(id);
}
