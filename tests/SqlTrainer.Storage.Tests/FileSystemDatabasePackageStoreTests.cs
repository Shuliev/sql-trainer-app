using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using SqlTrainer.Core;
using SqlTrainer.Core.Models;

namespace SqlTrainer.Storage.Tests;

public sealed class FileSystemDatabasePackageStoreTests : IDisposable
{
    private const string ScriptV1 = "CREATE TABLE kunde (id INTEGER PRIMARY KEY, name TEXT); INSERT INTO kunde (name) VALUES ('Anna');";
    private const string ScriptV2 = "CREATE TABLE auto (id INTEGER PRIMARY KEY);";

    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"sqltrainer-tests-{Guid.NewGuid():N}");
    private readonly FileSystemDatabasePackageStore _store;

    public FileSystemDatabasePackageStoreTests()
    {
        _store = new FileSystemDatabasePackageStore(_directory, NullLogger<FileSystemDatabasePackageStore>.Instance);
    }

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public void ConstructorCreatesWritableDirectory()
    {
        Assert.Equal(_directory, _store.Location);
        Assert.True(Directory.Exists(_directory));
        Assert.Empty(_store.ListNames());
    }

    [Fact]
    public async Task SaveAsyncWritesFilesAndListsDatabase()
    {
        await _store.SaveAsync("Fuhrpark", Package(("datenbank.sql", ScriptV1)));

        Assert.True(_store.Exists("Fuhrpark"));
        Assert.Equal(["Fuhrpark"], _store.ListNames());
        Assert.Equal(ScriptV1, await File.ReadAllTextAsync(Path.Combine(_directory, "Fuhrpark", "datenbank.sql")));
    }

    [Fact]
    public async Task SaveAsyncCreatesDatabaseFileFromScript()
    {
        await _store.SaveAsync("Fuhrpark", Package(("datenbank.sql", ScriptV1)));

        Assert.Equal("Anna", QueryScalar(_store.GetFilePath("Fuhrpark"), "SELECT name FROM kunde"));
    }

    [Fact]
    public async Task SaveAsyncReleasesDatabaseFile()
    {
        await _store.SaveAsync("Fuhrpark", Package(("datenbank.sql", ScriptV1)));

        // Fails with an IOException while a pooled connection still holds the file (Windows).
        File.Delete(_store.GetFilePath("Fuhrpark"));
    }

    [Fact]
    public async Task SaveAsyncExistingDatabaseReplacesIt()
    {
        await _store.SaveAsync("Fuhrpark", Package(("datenbank.sql", ScriptV1), ("alt.txt", "x")));

        await _store.SaveAsync("Fuhrpark", Package(("datenbank.sql", ScriptV2)));

        Assert.Equal(
            ["datenbank.db", "datenbank.sql"],
            Directory.GetFiles(Path.Combine(_directory, "Fuhrpark")).Select(Path.GetFileName).Order());
        Assert.Equal(ScriptV2, await File.ReadAllTextAsync(Path.Combine(_directory, "Fuhrpark", "datenbank.sql")));
        Assert.Equal(0L, QueryScalar(_store.GetFilePath("Fuhrpark"), "SELECT COUNT(*) FROM auto"));
    }

    [Fact]
    public async Task SaveAsyncFailingScriptThrowsWithSqliteMessageAndKeepsOldDatabase()
    {
        await _store.SaveAsync("Fuhrpark", Package(("datenbank.sql", ScriptV1)));

        var exception = await Assert.ThrowsAsync<InvalidDatabasePackageException>(() =>
            _store.SaveAsync("Fuhrpark", Package(("datenbank.sql", "CREATE TABLE ok (id INTEGER); INSERT INTO fehlt VALUES (1);"))));

        Assert.Contains("no such table: fehlt", exception.Message, StringComparison.Ordinal);
        Assert.Equal(["Fuhrpark"], Directory.EnumerateFileSystemEntries(_directory).Select(Path.GetFileName));
        Assert.Equal(ScriptV1, await File.ReadAllTextAsync(Path.Combine(_directory, "Fuhrpark", "datenbank.sql")));
        Assert.Equal("Anna", QueryScalar(_store.GetFilePath("Fuhrpark"), "SELECT name FROM kunde"));
    }

    [Fact]
    public async Task SaveAsyncFailingScriptForNewDatabaseLeavesNothing()
    {
        await Assert.ThrowsAsync<InvalidDatabasePackageException>(() =>
            _store.SaveAsync("Fuhrpark", Package(("datenbank.sql", "SELEKT 1;"))));

        Assert.Empty(Directory.EnumerateFileSystemEntries(_directory));
    }

    [Fact]
    public async Task SaveAsyncScriptIsRunInOneTransaction()
    {
        // The first statement would succeed on its own; the whole script must roll back, so nothing may remain.
        await Assert.ThrowsAsync<InvalidDatabasePackageException>(() =>
            _store.SaveAsync("Fuhrpark", Package(("datenbank.sql", "CREATE TABLE a (id INTEGER); CREATE TABLE a (id INTEGER);"))));

        Assert.Empty(Directory.EnumerateFileSystemEntries(_directory));
    }

    [Fact]
    public async Task SaveAsyncWithoutScriptThrows()
    {
        await Assert.ThrowsAsync<InvalidDatabasePackageException>(() => _store.SaveAsync("Fuhrpark", Package(("beschreibung.txt", "x"))));

        Assert.Empty(Directory.EnumerateFileSystemEntries(_directory));
    }

    [Theory]
    [InlineData("")]
    [InlineData("..")]
    [InlineData(".hidden")]
    [InlineData("a/b")]
    [InlineData("a\\b")]
    public async Task SaveAsyncInvalidNameThrowsAndWritesNothing(string name)
    {
        await Assert.ThrowsAsync<InvalidDatabasePackageException>(() => _store.SaveAsync(name, Package(("datenbank.sql", ScriptV1))));

        Assert.Empty(Directory.EnumerateFileSystemEntries(_directory));
    }

    [Fact]
    public async Task SaveAsyncInvalidFileNameThrowsAndLeavesNoTemporaryFolder()
    {
        await Assert.ThrowsAsync<InvalidDatabasePackageException>(() => _store.SaveAsync("Fuhrpark", Package(("../evil.txt", "x"))));

        Assert.Empty(Directory.EnumerateFileSystemEntries(_directory));
        Assert.False(File.Exists(Path.Combine(Path.GetDirectoryName(_directory)!, "evil.txt")));
    }

    [Fact]
    public void ListNamesIgnoresHiddenFolders()
    {
        Directory.CreateDirectory(Path.Combine(_directory, ".import-leftover"));

        Assert.Empty(_store.ListNames());
    }

    [Fact]
    public async Task ReadFileAsyncReturnsStoredContent()
    {
        await _store.SaveAsync("Kino (1)", Package(("datenbank.sql", ScriptV1)));

        var content = await _store.ReadFileAsync("Kino (1)", "datenbank.sql");

        Assert.Equal(ScriptV1, System.Text.Encoding.UTF8.GetString(content!));
    }

    [Theory]
    [InlineData("Fuhrpark", "fehlt.txt")]
    [InlineData("Unbekannt", "datenbank.sql")]
    [InlineData("..", "datenbank.sql")]
    [InlineData("Fuhrpark", "../datenbank.sql")]
    public async Task ReadFileAsyncMissingOrInvalidReturnsNull(string databaseName, string fileName)
    {
        await _store.SaveAsync("Fuhrpark", Package(("datenbank.sql", ScriptV1)));

        Assert.Null(await _store.ReadFileAsync(databaseName, fileName));
    }

    [Fact]
    public void GetFilePathReturnsDatabaseFileInsideTheDatabaseFolder()
    {
        Assert.Equal(Path.Combine(_directory, "Fuhrpark", "datenbank.db"), _store.GetFilePath("Fuhrpark"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("..")]
    [InlineData(".hidden")]
    [InlineData("a/b")]
    [InlineData("a\\b")]
    public void GetFilePathInvalidNameThrows(string name)
    {
        Assert.Throws<ArgumentException>(() => _store.GetFilePath(name));
    }

    [Fact]
    public async Task EnsureDatabaseFileAsyncCreatesFileFromScript()
    {
        CreateScriptOnlyFolder("Bundled", ScriptV1);

        await _store.EnsureDatabaseFileAsync("Bundled");

        Assert.Equal(1L, QueryScalar(_store.GetFilePath("Bundled"), "SELECT COUNT(*) FROM kunde"));
        Assert.Equal(["datenbank.db", "datenbank.sql"], Directory.GetFiles(Path.Combine(_directory, "Bundled")).Select(Path.GetFileName).Order());
    }

    [Fact]
    public async Task EnsureDatabaseFileAsyncKeepsExistingFile()
    {
        CreateScriptOnlyFolder("Bundled", ScriptV1);
        await _store.EnsureDatabaseFileAsync("Bundled");
        await File.WriteAllTextAsync(Path.Combine(_directory, "Bundled", "datenbank.sql"), ScriptV2);

        await _store.EnsureDatabaseFileAsync("Bundled");

        Assert.Equal(1L, QueryScalar(_store.GetFilePath("Bundled"), "SELECT COUNT(*) FROM kunde"));
    }

    [Fact]
    public async Task EnsureDatabaseFileAsyncParallelCallsDoNotFail()
    {
        CreateScriptOnlyFolder("Bundled", ScriptV1);

        await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() => _store.EnsureDatabaseFileAsync("Bundled"))));

        Assert.Equal(1L, QueryScalar(_store.GetFilePath("Bundled"), "SELECT COUNT(*) FROM kunde"));
        Assert.DoesNotContain(Directory.GetFiles(Path.Combine(_directory, "Bundled")), file => file.EndsWith(".tmp", StringComparison.Ordinal));
    }

    [Fact]
    public async Task EnsureDatabaseFileAsyncBrokenScriptThrowsAndLeavesNoFile()
    {
        CreateScriptOnlyFolder("Bundled", "CREATE TABLE (");

        var ex = await Assert.ThrowsAsync<InvalidDatabasePackageException>(() => _store.EnsureDatabaseFileAsync("Bundled"));

        Assert.Contains("datenbank.sql", ex.Message, StringComparison.Ordinal);
        Assert.Equal(["datenbank.sql"], Directory.GetFiles(Path.Combine(_directory, "Bundled")).Select(Path.GetFileName));
    }

    [Fact]
    public async Task EnsureDatabaseFileAsyncUnknownDatabaseThrows() =>
        await Assert.ThrowsAsync<InvalidDatabasePackageException>(() => _store.EnsureDatabaseFileAsync("Unbekannt"));

    [Fact]
    public async Task EnsureDatabaseFileAsyncInvalidNameThrows() =>
        await Assert.ThrowsAsync<ArgumentException>(() => _store.EnsureDatabaseFileAsync("..\\x"));

    [Fact]
    public async Task EnsureDatabaseFileAsyncNormalizesMySqlScriptsAndComparesTextCaseInsensitively()
    {
        CreateScriptOnlyFolder("Mysql", "CREATE TABLE person (id INT AUTO_INCREMENT PRIMARY KEY, name VARCHAR(50)) ENGINE=InnoDB; INSERT INTO person (name) VALUES ('Anna');");

        await _store.EnsureDatabaseFileAsync("Mysql");

        var file = _store.GetFilePath("Mysql");
        Assert.Equal(1L, QueryScalar(file, "SELECT COUNT(*) FROM person WHERE name = 'ANNA'"));
        Assert.Equal(1L, QueryScalar(file, "SELECT COUNT(*) FROM (SELECT DISTINCT name FROM person UNION SELECT 'anna')"));
    }

    [Fact]
    public async Task SaveAsyncKeepsScriptAndBuildsCaseInsensitiveDatabase()
    {
        await _store.SaveAsync("Fuhrpark", Package(("datenbank.sql", ScriptV1)));

        Assert.Equal(1L, QueryScalar(_store.GetFilePath("Fuhrpark"), "SELECT COUNT(*) FROM kunde WHERE name = 'anna'"));
    }

    /// <summary>A database folder as shipped with the app: only the package files, no <c>datenbank.db</c>.</summary>
    private void CreateScriptOnlyFolder(string name, string script)
    {
        var folder = Path.Combine(_directory, name);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "datenbank.sql"), script);
    }

    private static DatabasePackage Package(params (string Name, string Content)[] files) =>
        new(files.ToDictionary(file => file.Name, file => System.Text.Encoding.UTF8.GetBytes(file.Content)));

    private static object? QueryScalar(string databaseFile, string sql)
    {
        var connectionString = new SqliteConnectionStringBuilder { DataSource = databaseFile, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString();
        using var connection = new SqliteConnection(connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }
}
