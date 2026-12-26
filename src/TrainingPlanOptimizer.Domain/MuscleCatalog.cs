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
    public static IReadOnlyList<MuscleDefinition> All { get; } =
    [
        new(new("upper-chest"), "Upper chest", "Chest"),
        new(new("lower-chest"), "Lower chest", "Chest"),
        new(new("lats"), "Lats", "Back"),
        new(new("upper-back"), "Upper back", "Back"),
        new(new("spinal-erectors"), "Spinal erectors", "Back"),
        new(new("front-deltoids"), "Front deltoids", "Shoulders"),
        new(new("side-deltoids"), "Side deltoids", "Shoulders"),
        new(new("rear-deltoids"), "Rear deltoids", "Shoulders"),
        new(new("biceps"), "Biceps", "Arms"),
        new(new("triceps"), "Triceps", "Arms"),
        new(new("forearms"), "Forearms", "Arms"),
        new(new("abs"), "Abs", "Core"),
        new(new("obliques"), "Obliques", "Core"),
        new(new("quadriceps"), "Quadriceps", "Legs"),
        new(new("hamstrings"), "Hamstrings", "Legs"),
        new(new("glutes"), "Glutes", "Legs"),
        new(new("adductors"), "Adductors", "Legs"),
        new(new("abductors"), "Abductors", "Legs"),
        new(new("calves"), "Calves", "Legs")
    ];

    private static readonly HashSet<MuscleId> KnownIds = All.Select(m => m.Id).ToHashSet();

    public static bool Contains(MuscleId id) => KnownIds.Contains(id);
}
