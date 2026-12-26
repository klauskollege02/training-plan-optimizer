namespace TrainingPlanOptimizer.Domain;

public enum MappingSource
{
    CuratedDefault,
    UserOverride
}

public sealed record MuscleContribution
{
    public MuscleId MuscleId { get; }
    public decimal Value { get; }

    public MuscleContribution(MuscleId muscleId, decimal value)
    {
        if (!MuscleCatalog.Contains(muscleId))
            throw new ArgumentException($"Unknown muscle identifier: {muscleId}.", nameof(muscleId));
        if (value is < 0m or > 1m)
            throw new ArgumentOutOfRangeException(nameof(value), "Contribution must be between 0.00 and 1.00.");
        if (decimal.Round(value, 2) != value)
            throw new ArgumentException("Contribution may have at most two decimal places.", nameof(value));

        MuscleId = muscleId;
        Value = value;
    }

    public static MuscleContribution FromDouble(MuscleId muscleId, double value)
    {
        if (!double.IsFinite(value))
            throw new ArgumentOutOfRangeException(nameof(value), "Contribution must be a finite number.");

        try
        {
            return new MuscleContribution(muscleId, (decimal)value);
        }
        catch (OverflowException exception)
        {
            throw new ArgumentOutOfRangeException(nameof(value), "Contribution is outside the supported decimal range.", exception);
        }
    }
}

public sealed class ExerciseMapping
{
    private readonly IReadOnlyList<MuscleContribution> _contributions;

    public MappingSource Source { get; }
    public string? Revision { get; }
    public IReadOnlyList<MuscleContribution> Contributions => _contributions;
    public bool IsMapped => _contributions.Count > 0;

    public ExerciseMapping(
        MappingSource source,
        IEnumerable<MuscleContribution> contributions,
        string? revision = null)
    {
        ArgumentNullException.ThrowIfNull(contributions);

        if (!Enum.IsDefined(source))
            throw new ArgumentOutOfRangeException(nameof(source));
        if (source == MappingSource.CuratedDefault && string.IsNullOrWhiteSpace(revision))
            throw new ArgumentException("Curated mappings require a revision.", nameof(revision));

        var items = contributions.ToArray();
        if (items.GroupBy(c => c.MuscleId).Any(group => group.Count() > 1))
            throw new ArgumentException("A muscle may appear only once in an exercise mapping.", nameof(contributions));

        Source = source;
        Revision = string.IsNullOrWhiteSpace(revision) ? null : revision.Trim();
        _contributions = Array.AsReadOnly(items);
    }

    public static ExerciseMapping Unmapped(MappingSource source = MappingSource.CuratedDefault, string revision = "1.0")
        => new(source, [], revision);
}

public sealed class Exercise
{
    public string Id { get; }
    public string Name { get; }
    public ExerciseMapping Mapping { get; }
    public bool IsMapped => Mapping.IsMapped;

    public Exercise(string id, string name, ExerciseMapping mapping)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("An exercise identifier is required.", nameof(id));
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("An exercise name is required.", nameof(name));

        Id = id.Trim();
        Name = name.Trim();
        Mapping = mapping ?? throw new ArgumentNullException(nameof(mapping));
    }
}
