using SqlTrainer.Core.Models;

namespace SqlTrainer.Core.Abstractions;

/// <summary>Describes the tables of a practice database.</summary>
public interface IDatabaseInspector
{
    /// <summary>Reads every table of the stored database in creation order (from its SQLite file, read-only).</summary>
    /// <param name="databaseName">Name of the stored database; its <c>datenbank.db</c> must exist.</param>
    /// <param name="maxSampleRows">Upper limit for <see cref="DatabaseTable.SampleRows"/> per table.</param>
    /// <param name="cancellationToken">Cancels the reads.</param>
    /// <exception cref="InvalidDatabasePackageException">The file is missing or unreadable; the message is meant for the user.</exception>
    Task<IReadOnlyList<DatabaseTable>> InspectAsync(string databaseName, int maxSampleRows, CancellationToken cancellationToken = default);
}
