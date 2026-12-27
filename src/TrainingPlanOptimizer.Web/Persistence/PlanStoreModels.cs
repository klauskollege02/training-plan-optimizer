namespace TrainingPlanOptimizer.Web.Persistence;

public sealed record StoredPlan(
    string Id,
    string Name,
    string MuscleTaxonomyRevision,
    string ExerciseCatalogRevision,
    IReadOnlyList<StoredSession> Sessions,
    IReadOnlyList<StoredMappingOverride> MappingOverrides);

public sealed record StoredSession(
    string Id,
    string Name,
    IReadOnlyList<StoredExerciseSelection> Exercises);

public sealed record StoredExerciseSelection(
    string Id,
    string Name,
    string? MappingRevision);

public sealed record StoredMappingOverride(
    string ExerciseId,
    IReadOnlyList<StoredMuscleContribution> Contributions);

public sealed record StoredMuscleContribution(string MuscleId, decimal Value);

public interface IPlanStore
{
    Task<byte[]> ExportAsync(CancellationToken cancellationToken = default);
    Task RestoreAsync(Stream backup, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<StoredPlan>> ListAsync(CancellationToken cancellationToken = default);\n    Task<StoredPlan> GetOrCreateFirstPlanAsync(StoredPlan initialPlan, CancellationToken cancellationToken = default);
    Task<StoredPlan?> GetAsync(string id, CancellationToken cancellationToken = default);
    Task SaveAsync(StoredPlan plan, CancellationToken cancellationToken = default);
    Task DeleteAsync(string id, CancellationToken cancellationToken = default);
}
