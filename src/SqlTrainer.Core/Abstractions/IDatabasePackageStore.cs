using SqlTrainer.Core.Models;

namespace SqlTrainer.Core.Abstractions;

/// <summary>Stores imported database packages on the local machine.</summary>
public interface IDatabasePackageStore
{
    /// <summary>Directory the packages are stored in (shown to the user).</summary>
    string Location { get; }

    IReadOnlyList<string> ListNames();

    bool Exists(string databaseName);

    /// <summary>Saves the package under <paramref name="databaseName"/>, replacing an existing one with the same name.</summary>
    Task SaveAsync(string databaseName, DatabasePackage package, CancellationToken cancellationToken = default);

    /// <summary>Reads one file of a stored package; <c>null</c> if the database or the file doesn't exist.</summary>
    Task<byte[]?> ReadFileAsync(string databaseName, string fileName, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates <c>datenbank.db</c> from <c>datenbank.sql</c> if the file doesn't exist yet (e.g. for the bundled databases).
    /// Safe to call concurrently; an existing file is never overwritten.
    /// </summary>
    /// <exception cref="InvalidDatabasePackageException">The database or its script is missing, or the script fails.</exception>
    Task EnsureDatabaseFileAsync(string databaseName, CancellationToken cancellationToken = default);
}
