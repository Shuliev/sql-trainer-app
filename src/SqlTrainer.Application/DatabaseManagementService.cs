using SqlTrainer.Core;
using SqlTrainer.Core.Abstractions;
using SqlTrainer.Core.Models;

namespace SqlTrainer.Application;

/// <summary>Use cases of the database management screen: list stored databases and import a package.</summary>
public sealed class DatabaseManagementService(IDatabasePackageReader reader, IDatabasePackageStore store, IExerciseFileParser parser)
{
    public string StorageLocation => store.Location;

    public IReadOnlyList<string> ListDatabases() => store.ListNames();

    public bool Exists(string databaseName) => store.Exists(databaseName);

    /// <summary>
    /// Validates the ZIP and its <c>aufgaben.txt</c> and stores the package under <paramref name="databaseName"/>,
    /// replacing an existing database. If anything is invalid, nothing is stored.
    /// </summary>
    /// <returns>Warnings for a stored package (it works, but a result may differ from MySQL); empty if there are none.</returns>
    /// <exception cref="InvalidDatabasePackageException">The package is invalid; the message is meant for the user.</exception>
    public async Task<IReadOnlyList<string>> ImportAsync(Stream zipStream, string databaseName, CancellationToken cancellationToken = default)
    {
        var package = await reader.ReadAsync(zipStream, cancellationToken);
        var exercises = ValidateExercises(package);
        await store.SaveAsync(databaseName, package, cancellationToken);
        return GetWarnings(exercises);
    }

    private List<ExerciseDefinition> ValidateExercises(DatabasePackage package)
    {
        if (!package.Files.TryGetValue(ExerciseService.ExerciseFileName, out var bytes))
        {
            throw new InvalidDatabasePackageException($"Die Datei \"{ExerciseService.ExerciseFileName}\" fehlt.");
        }

        var exercises = parser.Parse(Utf8Text.Decode(bytes, ExerciseService.ExerciseFileName));

        var errors = DatabasePackageFormat.GetExerciseSetErrors(exercises);
        if (errors.Count > 0)
        {
            throw new InvalidDatabasePackageException(
                $"Die Datei {ExerciseService.ExerciseFileName} ist fehlerhaft:" + Environment.NewLine + string.Join(Environment.NewLine, errors));
        }

        return [.. exercises];
    }

    private static List<string> GetWarnings(List<ExerciseDefinition> exercises) =>
    [
        .. exercises
            .Where(e => SqlText.ContainsDivision(e.SampleSolution))
            .Select(e => $"Aufgabe {e.Number}: Die Musterlösung enthält eine Division. SQLite rechnet 5/2 = 2, MySQL 2.5 – Ergebnis prüfen."),
    ];
}
