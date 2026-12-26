namespace TrainingPlanOptimizer.Domain;

public sealed class TrainingSession
{
    private readonly IReadOnlyList<Exercise> _exercises;

    public string Id { get; }
    public string Name { get; }
    public IReadOnlyList<Exercise> Exercises => _exercises;

    public TrainingSession(string id, string name, IEnumerable<Exercise>? exercises = null)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("A session identifier is required.", nameof(id));
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("A session name is required.", nameof(name));

        var items = (exercises ?? []).ToArray();
        if (items.GroupBy(e => e.Id, StringComparer.OrdinalIgnoreCase).Any(group => group.Count() > 1))
            throw new ArgumentException("An exercise may be selected only once per session.", nameof(exercises));

        Id = id.Trim();
        Name = name.Trim();
        _exercises = Array.AsReadOnly(items);
    }

    public TrainingSession AddExercise(Exercise exercise)
    {
        ArgumentNullException.ThrowIfNull(exercise);
        if (_exercises.Any(existing => string.Equals(existing.Id, exercise.Id, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException($"Exercise '{exercise.Id}' is already in this session.", nameof(exercise));

        return new TrainingSession(Id, Name, _exercises.Append(exercise));
    }

    public TrainingSession RemoveExercise(string exerciseId)
    {
        if (string.IsNullOrWhiteSpace(exerciseId))
            throw new ArgumentException("An exercise identifier is required.", nameof(exerciseId));

        return new TrainingSession(Id, Name,
            _exercises.Where(exercise => !string.Equals(exercise.Id, exerciseId, StringComparison.OrdinalIgnoreCase)));
    }
}

public sealed class TrainingPlan
{
    private readonly IReadOnlyList<TrainingSession> _sessions;

    public string Id { get; }
    public string Name { get; }
    public IReadOnlyList<TrainingSession> Sessions => _sessions;

    public TrainingPlan(string id, string name, IEnumerable<TrainingSession>? sessions = null)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("A plan identifier is required.", nameof(id));
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("A plan name is required.", nameof(name));

        var items = (sessions ?? []).ToArray();
        if (items.GroupBy(s => s.Id, StringComparer.OrdinalIgnoreCase).Any(group => group.Count() > 1))
            throw new ArgumentException("A session identifier may appear only once in a plan.", nameof(sessions));

        Id = id.Trim();
        Name = name.Trim();
        _sessions = Array.AsReadOnly(items);
    }
}
