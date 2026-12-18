using Microsoft.Data.Sqlite;
using SqlTrainer.Core.Abstractions;

namespace SqlTrainer.Execution.Tests;

/// <summary>A temp folder with one <c>datenbank.db</c> per database name; also the locator for it.</summary>
internal sealed class TestDatabaseFolder : IExerciseDatabaseLocator, IDisposable
{
    public string Root { get; } = Path.Combine(Path.GetTempPath(), $"sqltrainer-test-{Guid.NewGuid():N}");

    public TestDatabaseFolder() => Directory.CreateDirectory(Root);

    public void Dispose() => Directory.Delete(Root, recursive: true);

    public string GetFilePath(string databaseName)
    {
        if (string.IsNullOrWhiteSpace(databaseName) || databaseName.StartsWith('.'))
        {
            throw new ArgumentException("Ungültiger Datenbankname.", nameof(databaseName));
        }

        return Path.Combine(Root, databaseName, "datenbank.db");
    }

    public void CreateDatabase(string name, string script)
    {
        var folder = Path.Combine(Root, name);
        Directory.CreateDirectory(folder);
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = GetFilePath(name),
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = false,
        }.ToString();
        using var connection = new SqliteConnection(connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = script;
        command.ExecuteNonQuery();
    }
}
