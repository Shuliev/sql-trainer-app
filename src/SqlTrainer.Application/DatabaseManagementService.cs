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
    /// <exception cref="InvalidDatabasePackageException">The package is invalid; the message is meant for the user.</exception>
    public async Task ImportAsync(Stream zipStream, string databaseName, CancellationToken cancellationToken = default)
    {
        var package = await reader.ReadAsync(zipStream, cancellationToken);
        ValidateExercises(package);
        await store.SaveAsync(databaseName, package, cancellationToken);
    }

    private void ValidateExercises(DatabasePackage package)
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
    }
}
