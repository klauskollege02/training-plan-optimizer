using System.Text.Json;
using System.Text.Json.Nodes;

namespace TrainingPlanOptimizer.Web.Persistence;

/// <summary>
/// Small single-user store. Writes are serialized and atomically replace the previous file.
/// Schema changes are explicit and unknown future versions fail closed.
/// </summary>
public sealed class JsonPlanStore : IPlanStore
{
    public const int CurrentSchemaVersion = 1;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    private readonly string _filePath;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public JsonPlanStore(string dataDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);
        Directory.CreateDirectory(dataDirectory);
        _filePath = Path.Combine(dataDirectory, "plans.json");
    }

    public async Task<byte[]> ExportAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var document = await ReadDocumentAsync(cancellationToken);
            return JsonSerializer.SerializeToUtf8Bytes(document, JsonOptions);
        }
        finally { _gate.Release(); }
    }

    public async Task RestoreAsync(Stream backup, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(backup);
        if (!backup.CanRead) throw new ArgumentException("The backup stream must be readable.", nameof(backup));

        await _gate.WaitAsync(cancellationToken);
        try
        {
            JsonNode? node;
            try
            {
                node = await JsonNode.ParseAsync(backup, cancellationToken: cancellationToken);
            }
            catch (JsonException exception)
            {
                throw new InvalidDataException("The backup is not valid JSON.", exception);
            }

            if (node is not JsonObject documentNode)
                throw new InvalidDataException("The backup root must be a JSON object.");

            int version;
            try
            {
                version = documentNode["schemaVersion"]?.GetValue<int>()
                    ?? throw new InvalidDataException("The backup must declare its schemaVersion.");
            }
            catch (InvalidOperationException exception)
            {
                throw new InvalidDataException("The backup schemaVersion must be an integer.", exception);
            }

            if (version != CurrentSchemaVersion)
                throw new InvalidDataException($"Backup schema {version} is not supported; expected schema {CurrentSchemaVersion}.");

            StoreDocument document;
            try
            {
                document = documentNode.Deserialize<StoreDocument>(JsonOptions)
                    ?? throw new InvalidDataException("The backup could not be deserialized.");
                ValidateDocument(document);
            }
            catch (JsonException exception)
            {
                throw new InvalidDataException("The backup structure is invalid.", exception);
            }
            catch (ArgumentException exception)
            {
                throw new InvalidDataException("The backup contains invalid plan data.", exception);
            }

            // Validation completes before the atomic replacement; a rejected backup
            // can never damage the currently stored plans.
            await WriteDocumentAsync(document, cancellationToken);
        }
        finally { _gate.Release(); }
    }

    public async Task<IReadOnlyList<StoredPlan>> ListAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try { return (await ReadDocumentAsync(cancellationToken)).Plans.AsReadOnly(); }
        finally { _gate.Release(); }
    }

    public async Task<StoredPlan> GetOrCreateFirstPlanAsync(StoredPlan initialPlan, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(initialPlan);
        Validate(initialPlan);
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var document = await ReadDocumentAsync(cancellationToken);
            if (document.Plans.Count > 0) return document.Plans[0];

            // Keep the empty-store check and initial write under the same gate so
            // simultaneous first visits in this application instance share one workspace.
            document.Plans.Add(initialPlan);
            await WriteDocumentAsync(document, cancellationToken);
            return initialPlan;
        }
        finally { _gate.Release(); }
    }

    public async Task<StoredPlan?> GetAsync(string id, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        await _gate.WaitAsync(cancellationToken);
        try { return (await ReadDocumentAsync(cancellationToken)).Plans.SingleOrDefault(p => p.Id == id); }
        finally { _gate.Release(); }
    }

    public async Task SaveAsync(StoredPlan plan, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plan);
        Validate(plan);
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var document = await ReadDocumentAsync(cancellationToken);
            var index = document.Plans.FindIndex(p => p.Id == plan.Id);
            if (index < 0) document.Plans.Add(plan);
            else document.Plans[index] = plan;
            await WriteDocumentAsync(document, cancellationToken);
        }
        finally { _gate.Release(); }
    }

    public async Task DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var document = await ReadDocumentAsync(cancellationToken);
            if (document.Plans.RemoveAll(p => p.Id == id) > 0)
                await WriteDocumentAsync(document, cancellationToken);
        }
        finally { _gate.Release(); }
    }

    private async Task<StoreDocument> ReadDocumentAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(_filePath)) return new StoreDocument();
        try
        {
            var json = await File.ReadAllTextAsync(_filePath, cancellationToken);
            var node = JsonNode.Parse(json) as JsonObject
                ?? throw new InvalidDataException("The plan store root must be a JSON object.");
            var version = node["schemaVersion"]?.GetValue<int>() ?? 0;
            var wasMigrated = version < CurrentSchemaVersion;
            while (version < CurrentSchemaVersion)
            {
                node = version switch
                {
                    0 => MigrateV0ToV1(node),
                    _ => throw new InvalidDataException($"No migration exists from schema version {version}.")
                };
                version = node["schemaVersion"]!.GetValue<int>();
            }
            if (version != CurrentSchemaVersion)
                throw new InvalidDataException($"Plan store schema {version} is newer than supported schema {CurrentSchemaVersion}.");

            var document = node.Deserialize<StoreDocument>(JsonOptions)
                ?? throw new InvalidDataException("The plan store could not be deserialized.");
            ValidateDocument(document);
            if (wasMigrated)
                await WriteDocumentAsync(document, cancellationToken);
            return document;
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException("The plan store contains invalid JSON.", exception);
        }
    }

    // Version 0 stored a mappingOverride inline on an exercise selection. Version 1
    // moves overrides to a plan-level collection, keeping curated catalog revisions
    // on selections and user-owned values separate from shared defaults.
    private static JsonObject MigrateV0ToV1(JsonObject source)
    {
        var migrated = (JsonObject)source.DeepClone();
        foreach (var planNode in migrated["plans"]?.AsArray() ?? [])
        {
            if (planNode is not JsonObject plan) continue;
            var overrides = plan["mappingOverrides"] is JsonArray existingOverrides
                ? (JsonArray)existingOverrides.DeepClone()
                : new JsonArray();
            foreach (var sessionNode in plan["sessions"]?.AsArray() ?? [])
            {
                if (sessionNode is not JsonObject session) continue;
                foreach (var exerciseNode in session["exercises"]?.AsArray() ?? [])
                {
                    if (exerciseNode is not JsonObject exercise) continue;
                    if (exercise["mappingOverride"] is JsonObject mappingOverride)
                    {
                        var moved = (JsonObject)mappingOverride.DeepClone();
                        moved["exerciseId"] = exercise["id"]?.DeepClone();
                        overrides.Add(moved);
                        exercise.Remove("mappingOverride");
                    }
                }
            }
            plan["mappingOverrides"] = overrides;
        }
        migrated["schemaVersion"] = CurrentSchemaVersion;
        return migrated;
    }

    private async Task WriteDocumentAsync(StoreDocument document, CancellationToken cancellationToken)
    {
        document.SchemaVersion = CurrentSchemaVersion;
        var temporaryPath = _filePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await using (var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write,
                FileShare.None, 4096, FileOptions.Asynchronous | FileOptions.WriteThrough))
            {
                await JsonSerializer.SerializeAsync(stream, document, JsonOptions, cancellationToken);
                await stream.FlushAsync(cancellationToken);
            }
            File.Move(temporaryPath, _filePath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
        }
    }

    private static void ValidateDocument(StoreDocument document)
    {
        if (document.SchemaVersion != CurrentSchemaVersion)
            throw new InvalidDataException("Unexpected plan store schema version.");
        if (document.Plans is null)
            throw new InvalidDataException("The plan collection is required.");
        if (document.Plans.Any(plan => plan is null))
            throw new InvalidDataException("The plan collection cannot contain null entries.");
        if (document.Plans.Select(p => p.Id).Distinct(StringComparer.Ordinal).Count() != document.Plans.Count)
            throw new InvalidDataException("Plan identifiers must be unique.");

        foreach (var plan in document.Plans)
        {
            if (plan.Sessions is null || plan.MappingOverrides is null)
                throw new InvalidDataException("Plans must include sessions and mappingOverrides collections.");
            if (plan.Sessions.Any(session => session is null || session.Exercises is null))
                throw new InvalidDataException("Sessions and their exercise collections cannot be null.");
            if (plan.Sessions.SelectMany(session => session.Exercises).Any(exercise => exercise is null))
                throw new InvalidDataException("Exercise selections cannot be null.");
            if (plan.MappingOverrides.Any(mapping => mapping is null || mapping.Contributions is null))
                throw new InvalidDataException("Mapping overrides and their contributions cannot be null.");
            if (plan.MappingOverrides.SelectMany(mapping => mapping.Contributions).Any(contribution => contribution is null))
                throw new InvalidDataException("Mapping contributions cannot be null.");
            Validate(plan);
        }
    }

    private static void Validate(StoredPlan plan)
    {
        if (string.IsNullOrWhiteSpace(plan.Id) || string.IsNullOrWhiteSpace(plan.Name))
            throw new ArgumentException("A plan identifier and name are required.", nameof(plan));
        if (string.IsNullOrWhiteSpace(plan.MuscleTaxonomyRevision) || string.IsNullOrWhiteSpace(plan.ExerciseCatalogRevision))
            throw new ArgumentException("Catalog revisions must be recorded with a plan.", nameof(plan));
        if (plan.Sessions.Select(s => s.Id).Distinct(StringComparer.Ordinal).Count() != plan.Sessions.Count)
            throw new ArgumentException("Session identifiers must be unique within a plan.", nameof(plan));
        foreach (var session in plan.Sessions)
        {
            if (string.IsNullOrWhiteSpace(session.Id) || string.IsNullOrWhiteSpace(session.Name))
                throw new ArgumentException("Session identifiers and names are required.", nameof(plan));
            if (session.Exercises.Any(e => string.IsNullOrWhiteSpace(e.Id) || string.IsNullOrWhiteSpace(e.Name)))
                throw new ArgumentException("Exercise identifiers and names are required.", nameof(plan));
            if (session.Exercises.Select(e => e.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count() != session.Exercises.Count)
                throw new ArgumentException("Exercise selections must be unique within a session.", nameof(plan));
        }
        if (plan.MappingOverrides.Select(m => m.ExerciseId).Distinct(StringComparer.OrdinalIgnoreCase).Count() != plan.MappingOverrides.Count)
            throw new ArgumentException("An exercise may have only one user mapping override.", nameof(plan));
        foreach (var mapping in plan.MappingOverrides)
        {
            if (string.IsNullOrWhiteSpace(mapping.ExerciseId))
                throw new ArgumentException("Mapping override exercise identifiers are required.", nameof(plan));
            if (mapping.Contributions.Select(c => c.MuscleId).Distinct(StringComparer.Ordinal).Count() != mapping.Contributions.Count)
                throw new ArgumentException("A muscle may occur only once in a mapping override.", nameof(plan));
            if (mapping.Contributions.Any(c => string.IsNullOrWhiteSpace(c.MuscleId) || c.Value is < 0m or > 1m || decimal.Round(c.Value, 2) != c.Value))
                throw new ArgumentException("Mapping override contributions must use known identifiers and values from 0.00 to 1.00 with at most two decimals.", nameof(plan));
        }
    }

    private sealed class StoreDocument
    {
        public StoreDocument() { }
        public int SchemaVersion { get; set; } = CurrentSchemaVersion;
        public List<StoredPlan> Plans { get; set; } = [];
    }
}
