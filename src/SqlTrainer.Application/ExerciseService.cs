using System.Text;
using SqlTrainer.Core;
using SqlTrainer.Core.Abstractions;
using SqlTrainer.Core.Models;

namespace SqlTrainer.Application;

/// <summary>Use cases of the training screens: list the stored databases and load one exercise together with its tables.</summary>
public sealed class ExerciseService(IDatabasePackageStore store, IExerciseFileParser parser, IDatabaseInspector inspector)
{
    public const string DescriptionFileName = "beschreibung.txt";
    public const string ExerciseFileName = "aufgaben.txt";
    public const string SetupScriptFileName = "datenbank.sql";
    public const string ErDiagramFileName = "er_diagramm.png";

    /// <summary>Number of sample rows shown per table.</summary>
    public const int SampleRowLimit = 5;

    private static readonly UTF8Encoding _strictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>
    /// Summaries of all stored databases, ordered by name. A broken package doesn't fail the list;
    /// its summary carries the message in <see cref="DatabaseSummary.Error"/>.
    /// </summary>
    public async Task<IReadOnlyList<DatabaseSummary>> ListDatabasesAsync(CancellationToken cancellationToken = default)
    {
        var summaries = new List<DatabaseSummary>();
        foreach (var name in store.ListNames())
        {
            var description = string.Empty;
            var exerciseCount = 0;
            string? error = null;
            try
            {
                description = GetScenario(await ReadTextAsync(name, DescriptionFileName, cancellationToken));
                exerciseCount = parser.Parse(await ReadTextAsync(name, ExerciseFileName, cancellationToken)).Count;
                await ReadTextAsync(name, SetupScriptFileName, cancellationToken);
            }
            catch (InvalidDatabasePackageException ex)
            {
                error = ex.Message;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                error = $"Die Datenbank konnte nicht gelesen werden: {ex.Message}";
            }

            summaries.Add(new DatabaseSummary(name, description, exerciseCount, error));
        }

        return summaries;
    }

    /// <summary>
    /// Loads exercise <paramref name="number"/> (the Nr from <c>aufgaben.txt</c>) of <paramref name="topicKey"/>
    /// (e.g. "select"); <c>null</c> if the database, topic or exercise doesn't exist.
    /// </summary>
    /// <exception cref="InvalidDatabasePackageException">A stored file is broken; the message is meant for the user.</exception>
    public async Task<ExerciseDetails?> GetExerciseAsync(string databaseName, string topicKey, int number, CancellationToken cancellationToken = default)
    {
        if (!TopicNames.TryParse(topicKey, out var topic) || !store.Exists(databaseName))
        {
            return null;
        }

        var exercises = parser.Parse(await ReadTextAsync(databaseName, ExerciseFileName, cancellationToken));
        var topicExercises = exercises.Where(e => e.Topic == topic).OrderBy(e => e.Number).ToList();
        var exercise = topicExercises.Find(e => e.Number == number);
        if (exercise is null)
        {
            return null;
        }

        var setupScript = await ReadTextAsync(databaseName, SetupScriptFileName, cancellationToken);
        var tables = await inspector.InspectAsync(setupScript, SampleRowLimit, cancellationToken);
        return new ExerciseDetails(databaseName, exercise, topicExercises, tables);
    }

    /// <summary>Scenario and per-topic exercise counts of one database; <c>null</c> if it doesn't exist.</summary>
    /// <exception cref="InvalidDatabasePackageException">A stored file is broken; the message is meant for the user.</exception>
    public async Task<DatabaseOverview?> GetOverviewAsync(string databaseName, CancellationToken cancellationToken = default)
    {
        if (!store.Exists(databaseName))
        {
            return null;
        }

        var description = GetScenario(await ReadTextAsync(databaseName, DescriptionFileName, cancellationToken));
        var exercises = parser.Parse(await ReadTextAsync(databaseName, ExerciseFileName, cancellationToken));
        var topics = Enum.GetValues<Topic>()
            .Select(topic => (Topic: topic, Items: exercises.Where(e => e.Topic == topic).OrderBy(e => e.Number).ToList()))
            .Select(group => new TopicSummary(group.Topic, group.Items.Count, group.Items.FirstOrDefault()?.Number))
            .ToList();
        return new DatabaseOverview(databaseName, description, topics);
    }

    /// <summary>PNG bytes of the ER diagram of <paramref name="databaseName"/>; <c>null</c> if the database or the file doesn't exist.</summary>
    public Task<byte[]?> GetErDiagramAsync(string databaseName, CancellationToken cancellationToken = default) =>
        store.ReadFileAsync(databaseName, ErDiagramFileName, cancellationToken);

    /// <summary>
    /// The scenario paragraph of <c>beschreibung.txt</c>. The recommended layout is a title line, a blank line and
    /// then the scenario; without a separate title line the first paragraph is used.
    /// </summary>
    private static string GetScenario(string description)
    {
        var paragraphs = description.ReplaceLineEndings("\n")
            .Split("\n\n", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var hasTitle = paragraphs.Length > 1 && !paragraphs[0].Contains('\n') && !paragraphs[0].EndsWith('.');
        return paragraphs.ElementAtOrDefault(hasTitle ? 1 : 0) ?? string.Empty;
    }

    private async Task<string> ReadTextAsync(string databaseName, string fileName, CancellationToken cancellationToken)
    {
        var bytes = await store.ReadFileAsync(databaseName, fileName, cancellationToken)
            ?? throw new InvalidDatabasePackageException($"Die Datei \"{fileName}\" fehlt.");
        try
        {
            return _strictUtf8.GetString(bytes).TrimStart('\uFEFF');
        }
        catch (DecoderFallbackException ex)
        {
            throw new InvalidDatabasePackageException($"Die Datei \"{fileName}\" ist nicht UTF-8-kodiert.", ex);
        }
    }
}

/// <summary>One stored database as shown in the database selection.</summary>
/// <param name="Name">Name of the stored database (its folder name).</param>
/// <param name="Description">Scenario paragraph of <c>beschreibung.txt</c>.</param>
/// <param name="ExerciseCount">Number of exercises in <c>aufgaben.txt</c>.</param>
/// <param name="Error">Why the package can't be used, meant for the user; <c>null</c> if it is ready.</param>
public sealed record DatabaseSummary(string Name, string Description, int ExerciseCount, string? Error);

/// <summary>Everything the topic selection of one database shows.</summary>
public sealed record DatabaseOverview(string Name, string Description, IReadOnlyList<TopicSummary> Topics);

/// <summary>One topic of a database; <paramref name="FirstNumber"/> is <c>null</c> if it has no exercises.</summary>
public sealed record TopicSummary(Topic Topic, int ExerciseCount, int? FirstNumber);

/// <summary>One exercise with everything the exercise screen shows.</summary>
/// <param name="DatabaseName">Name of the stored database (its folder name).</param>
/// <param name="Exercise">The requested exercise.</param>
/// <param name="TopicExercises">All exercises of the same topic, ordered by number (includes <paramref name="Exercise"/>).</param>
/// <param name="Tables">Tables of the practice database with sample rows.</param>
public sealed record ExerciseDetails(
    string DatabaseName,
    ExerciseDefinition Exercise,
    IReadOnlyList<ExerciseDefinition> TopicExercises,
    IReadOnlyList<DatabaseTable> Tables);
