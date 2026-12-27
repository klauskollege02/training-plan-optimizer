using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using TrainingPlanOptimizer.Domain;

namespace TrainingPlanOptimizer.Persistence;

public sealed record TrainingPlanStoreSnapshot(
    TrainingPlan? Plan,
    IReadOnlyList<Exercise> MappingOverrides);

/// <summary>
/// Stores the user's single plan and user-owned exercise mapping overrides in a local JSON file.
/// Curated catalog entries are snapshots only and are never rewritten by this store.
/// </summary>
public sealed class JsonTrainingPlanStore
{
    private const int CurrentSchemaVersion = 1;
    private static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();
    private readonly string _filePath;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public JsonTrainingPlanStore(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            throw new ArgumentException("A data file path is required.", nameof(filePath));

        _filePath = Path.GetFullPath(filePath);
    }

    public async Task<TrainingPlanStoreSnapshot> LoadAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (!File.Exists(_filePath))
                return new TrainingPlanStoreSnapshot(null, Array.Empty<Exercise>());

            var json = await File.ReadAllTextAsync(_filePath, cancellationToken);
            var (document, migrated) = Migrate(json);
            var snapshot = ToSnapshot(document);

            if (migrated)
                await WriteDocumentAsync(document, cancellationToken);

            return snapshot;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SaveAsync(TrainingPlanStoreSnapshot snapshot, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(snapshot.MappingOverrides);

        var overrideIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var exercise in snapshot.MappingOverrides)
        {
            ArgumentNullException.ThrowIfNull(exercise);
            if (exercise.Mapping.Source != MappingSource.UserOverride)
                throw new ArgumentException("Only user-owned mappings belong in the override collection.", nameof(snapshot));
            if (!overrideIds.Add(exercise.Id))
                throw new ArgumentException($"Duplicate mapping override for exercise '{exercise.Id}'.", nameof(snapshot));
        }

        var document = FromSnapshot(snapshot);
        await _gate.WaitAsync(cancellationToken);
        try
        {
            await WriteDocumentAsync(document, cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task WriteDocumentAsync(StoreDocument document, CancellationToken cancellationToken)
    {
        var directory = Path.GetDirectoryName(_filePath)!;
        Directory.CreateDirectory(directory);
        var temporaryPath = _filePath + "." + Guid.NewGuid().ToString("N") + ".tmp";

        try
        {
            var json = JsonSerializer.Serialize(document, JsonOptions);
            await File.WriteAllTextAsync(temporaryPath, json, cancellationToken);
            File.Move(temporaryPath, _filePath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
                File.Delete(temporaryPath);
        }
    }

    private static (StoreDocument Document, bool Migrated) Migrate(string json)
    {
        var root = JsonNode.Parse(json) as JsonObject
            ?? throw new InvalidDataException("The training-plan store must contain a JSON object.");
        var version = root["schemaVersion"]?.GetValue<int>() ?? 0;
        if (version > CurrentSchemaVersion)
            throw new InvalidDataException($"Store schema version {version} is newer than supported version {CurrentSchemaVersion}.");

        var migrated = false;
        while (version < CurrentSchemaVersion)
        {
            if (version == 0)
            {
                // Version 0 stored the plan only. User overrides are now a separate collection.
                root["mappingOverrides"] ??= new JsonArray();
                root["schemaVersion"] = 1;
                version = 1;
                migrated = true;
                continue;
            }

            throw new InvalidDataException($"No migration exists from store schema version {version}.");
        }

        var document = root.Deserialize<StoreDocument>(JsonOptions)
            ?? throw new InvalidDataException("The training-plan store is empty.");
        return (document, migrated);
    }

    private static TrainingPlanStoreSnapshot ToSnapshot(StoreDocument document)
    {
        var plan = document.Plan is null ? null : ToPlan(document.Plan);
        var overrides = (document.MappingOverrides ?? [])
            .Select(ToExercise)
            .ToArray();

        if (overrides.Any(exercise => exercise.Mapping.Source != MappingSource.UserOverride))
            throw new InvalidDataException("The mappingOverrides collection may contain only user-owned mappings.");

        if (overrides.Select(exercise => exercise.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count() != overrides.Length)
            throw new InvalidDataException("The mappingOverrides collection contains duplicate exercise identifiers.");

        return new TrainingPlanStoreSnapshot(plan, Array.AsReadOnly(overrides));
    }

    private static StoreDocument FromSnapshot(TrainingPlanStoreSnapshot snapshot)
        => new()
        {
            SchemaVersion = CurrentSchemaVersion,
            Plan = snapshot.Plan is null ? null : FromPlan(snapshot.Plan),
            MappingOverrides = snapshot.MappingOverrides.Select(FromExercise).ToList()
        };

    private static TrainingPlan ToPlan(PlanDocument document)
        => new(
            Required(document.Id, "plan identifier"),
            Required(document.Name, "plan name"),
            (document.Sessions ?? []).Select(session => new TrainingSession(
                Required(session.Id, "session identifier"),
                Required(session.Name, "session name"),
                (session.Exercises ?? []).Select(ToExercise))));

    private static PlanDocument FromPlan(TrainingPlan plan)
        => new()
        {
            Id = plan.Id,
            Name = plan.Name,
            Sessions = plan.Sessions.Select(session => new SessionDocument
            {
                Id = session.Id,
                Name = session.Name,
                Exercises = session.Exercises.Select(FromExercise).ToList()
            }).ToList()
        };

    private static Exercise ToExercise(ExerciseDocument document)
    {
        var source = document.Source;
        if (!Enum.IsDefined(source))
            throw new InvalidDataException($"Exercise '{document.Id}' has an invalid mapping source.");

        var contributions = (document.Contributions ?? []).Select(item =>
            new MuscleContribution(new MuscleId(Required(item.MuscleId, "muscle identifier")), item.Value)).ToArray();
        var mapping = new ExerciseMapping(source, contributions, document.Revision);
        return new Exercise(
            Required(document.Id, "exercise identifier"),
            Required(document.Name, "exercise name"),
            mapping);
    }

    private static ExerciseDocument FromExercise(Exercise exercise)
        => new()
        {
            Id = exercise.Id,
            Name = exercise.Name,
            Source = exercise.Mapping.Source,
            Revision = exercise.Mapping.Revision,
            Contributions = exercise.Mapping.Contributions.Select(contribution => new ContributionDocument
            {
                MuscleId = contribution.MuscleId.Value,
                Value = contribution.Value
            }).ToList()
        };

    private static string Required(string? value, string description)
        => !string.IsNullOrWhiteSpace(value)
            ? value
            : throw new InvalidDataException($"A {description} is required in the training-plan store.");

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions { WriteIndented = true };
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }

    private sealed class StoreDocument
    {
        public int SchemaVersion { get; set; } = CurrentSchemaVersion;
        public PlanDocument? Plan { get; set; }
        public List<ExerciseDocument>? MappingOverrides { get; set; } = [];
    }

    private sealed class PlanDocument
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public List<SessionDocument>? Sessions { get; set; } = [];
    }

    private sealed class SessionDocument
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public List<ExerciseDocument>? Exercises { get; set; } = [];
    }

    private sealed class ExerciseDocument
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public MappingSource Source { get; set; }
        public string? Revision { get; set; }
        public List<ContributionDocument>? Contributions { get; set; } = [];
    }

    private sealed class ContributionDocument
    {
        public string? MuscleId { get; set; }
        public decimal Value { get; set; }
    }
}
