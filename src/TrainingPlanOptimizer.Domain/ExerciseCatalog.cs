namespace TrainingPlanOptimizer.Domain;

public sealed record ExerciseCatalogEntry(
    string Id,
    string Name,
    string MovementVariant,
    string Rationale,
    string Provenance,
    string Reviewer,
    DateOnly RevisionDate,
    string ReviewStatus,
    Exercise Exercise);

public sealed class ExerciseCatalog
{
    public string DatasetVersion { get; }
    public string Notice { get; }
    public IReadOnlyList<ExerciseCatalogEntry> Entries { get; }

    private ExerciseCatalog(string datasetVersion, string notice, IReadOnlyList<ExerciseCatalogEntry> entries)
    {
        DatasetVersion = datasetVersion;
        Notice = notice;
        Entries = entries;
    }

    public static ExerciseCatalog Load()
    {
        var data = ReferenceDataLoader.LoadExerciseDataset();
        if (string.IsNullOrWhiteSpace(data.DatasetVersion))
            throw new InvalidDataException("The exercise catalog must declare a dataset version.");
        if (string.IsNullOrWhiteSpace(data.Notice))
            throw new InvalidDataException("The exercise catalog must include its estimate disclaimer.");

        var entries = data.Exercises.Select(item =>
        {
            if (string.IsNullOrWhiteSpace(item.Id) || string.IsNullOrWhiteSpace(item.Name))
                throw new InvalidDataException("Every catalog entry requires an identifier and searchable name.");
            if (string.IsNullOrWhiteSpace(item.MovementVariant) ||
                string.IsNullOrWhiteSpace(item.Rationale) ||
                string.IsNullOrWhiteSpace(item.Provenance) ||
                string.IsNullOrWhiteSpace(item.Reviewer) ||
                string.IsNullOrWhiteSpace(item.ReviewStatus) ||
                item.RevisionDate == default)
                throw new InvalidDataException($"Catalog entry '{item.Id}' is missing review metadata.");

            var contributions = item.Contributions.Select(contribution =>
                new MuscleContribution(new MuscleId(contribution.MuscleId), contribution.Value)).ToArray();
            var mapping = new ExerciseMapping(MappingSource.CuratedDefault, contributions, data.DatasetVersion);
            var exercise = new Exercise(item.Id, item.Name, mapping);

            return new ExerciseCatalogEntry(
                exercise.Id, exercise.Name, item.MovementVariant.Trim(), item.Rationale.Trim(),
                item.Provenance.Trim(), item.Reviewer.Trim(), item.RevisionDate, item.ReviewStatus.Trim(), exercise);
        }).ToArray();

        if (entries.Select(entry => entry.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count() != entries.Length)
            throw new InvalidDataException("The exercise catalog contains duplicate identifiers.");

        return new ExerciseCatalog(data.DatasetVersion.Trim(), data.Notice.Trim(), Array.AsReadOnly(entries));
    }

    public ExerciseCatalogEntry? FindById(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
            return null;
        return Entries.FirstOrDefault(entry => string.Equals(entry.Id, id.Trim(), StringComparison.OrdinalIgnoreCase));
    }
}
