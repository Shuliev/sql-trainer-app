using System.Text;
using SqlTrainer.Core;
using SqlTrainer.Core.Abstractions;
using SqlTrainer.Core.Models;

namespace SqlTrainer.Application.Tests;

public class DatabaseManagementServiceTests
{
    private readonly FakeReader _reader = new();
    private readonly FakeStore _store = new();
    private readonly FakeParser _parser = new();

    private DatabaseManagementService CreateService() => new(_reader, _store, _parser);

    [Fact]
    public async Task ImportAsyncValidPackageSavesUnderGivenName()
    {
        var service = CreateService();

        await service.ImportAsync(new MemoryStream(), "Fuhrpark");

        Assert.Same(_reader.Files, _store.Saved["Fuhrpark"].Files);
        Assert.Equal(["Fuhrpark"], service.ListDatabases());
        Assert.True(service.Exists("Fuhrpark"));
    }

    [Fact]
    public async Task ImportAsyncInvalidPackageSavesNothing()
    {
        _reader.Error = new InvalidDatabasePackageException("kaputt");

        await Assert.ThrowsAsync<InvalidDatabasePackageException>(() => CreateService().ImportAsync(new MemoryStream(), "Fuhrpark"));

        Assert.Empty(_store.Saved);
    }

    [Fact]
    public async Task ImportAsyncMissingExerciseFileSavesNothing()
    {
        _reader.Files.Remove("aufgaben.txt");

        var exception = await Assert.ThrowsAsync<InvalidDatabasePackageException>(() => CreateService().ImportAsync(new MemoryStream(), "Fuhrpark"));

        Assert.Contains("aufgaben.txt", exception.Message, StringComparison.Ordinal);
        Assert.Empty(_store.Saved);
    }

    [Fact]
    public async Task ImportAsyncExerciseFileNotUtf8SavesNothing()
    {
        _reader.Files["aufgaben.txt"] = [0x4B, 0xE4, 0x73, 0x65];

        var exception = await Assert.ThrowsAsync<InvalidDatabasePackageException>(() => CreateService().ImportAsync(new MemoryStream(), "Fuhrpark"));

        Assert.Contains("UTF-8", exception.Message, StringComparison.Ordinal);
        Assert.Empty(_store.Saved);
        Assert.Equal(0, _parser.Calls);
    }

    [Fact]
    public async Task ImportAsyncParserErrorSavesNothing()
    {
        _parser.Error = new InvalidDatabasePackageException("Die Datei aufgaben.txt ist fehlerhaft:");

        var exception = await Assert.ThrowsAsync<InvalidDatabasePackageException>(() => CreateService().ImportAsync(new MemoryStream(), "Fuhrpark"));

        Assert.Same(_parser.Error, exception);
        Assert.Empty(_store.Saved);
    }

    [Fact]
    public async Task ImportAsyncBrokenExerciseSetSavesNothingAndListsAllErrors()
    {
        _parser.Exercises = [.. FakeParser.ValidSet().Select(e => e.Number switch { 1 => e with { Hint = "" }, 2 => e with { Number = 0 }, _ => e })];

        var exception = await Assert.ThrowsAsync<InvalidDatabasePackageException>(() => CreateService().ImportAsync(new MemoryStream(), "Fuhrpark"));

        Assert.Contains("mindestens 1", exception.Message, StringComparison.Ordinal);
        Assert.Contains("Hilfestellung", exception.Message, StringComparison.Ordinal);
        Assert.Empty(_store.Saved);
    }

    [Fact]
    public async Task ImportAsyncWithoutDivisionHasNoWarnings()
    {
        var warnings = await CreateService().ImportAsync(new MemoryStream(), "Fuhrpark");

        Assert.Empty(warnings);
    }

    [Fact]
    public async Task ImportAsyncWarnsForEverySampleSolutionWithDivisionButStillSaves()
    {
        _parser.Exercises =
        [
            new(1, "SELECT", "A", "Tipp", "SELECT preis / 2 FROM t;"),
            new(2, "SELECT", "B", "Tipp", "SELECT '5/2' FROM t; -- 1/2"),
            new(3, "SELECT", "C", "Tipp", "SELECT 5/2;"),
        ];

        var warnings = await CreateService().ImportAsync(new MemoryStream(), "Fuhrpark");

        Assert.Equal(2, warnings.Count);
        Assert.StartsWith("Aufgabe 1: Die Musterlösung enthält eine Division.", warnings[0], StringComparison.Ordinal);
        Assert.Contains("5/2 = 2, MySQL 2.5", warnings[0], StringComparison.Ordinal);
        Assert.StartsWith("Aufgabe 3:", warnings[1], StringComparison.Ordinal);
        Assert.True(_store.Exists("Fuhrpark"));
    }

    private sealed class FakeReader : IDatabasePackageReader
    {
        public Dictionary<string, byte[]> Files { get; } = new() { ["aufgaben.txt"] = Encoding.UTF8.GetBytes("egal") };

        public DatabasePackage Package => new(Files);

        public Exception? Error { get; set; }

        public Task<DatabasePackage> ReadAsync(Stream zipStream, CancellationToken cancellationToken = default) =>
            Error is null ? Task.FromResult(Package) : Task.FromException<DatabasePackage>(Error);
    }

    private sealed class FakeParser : IExerciseFileParser
    {
        public IReadOnlyList<ExerciseDefinition> Exercises { get; set; } = ValidSet();

        public Exception? Error { get; set; }

        public int Calls { get; private set; }

        public IReadOnlyList<ExerciseDefinition> Parse(string content)
        {
            Calls++;
            return Error is null ? Exercises : throw Error;
        }

        public static List<ExerciseDefinition> ValidSet() =>
            [.. Enumerable.Range(1, 25).Select(n => new ExerciseDefinition(n, "SELECT", $"Aufgabe {n}", $"Tipp {n}", "SELECT 1;"))];
    }

    private sealed class FakeStore : IDatabasePackageStore
    {
        public Dictionary<string, DatabasePackage> Saved { get; } = [];

        public string Location => "/fake";

        public IReadOnlyList<string> ListNames() => [.. Saved.Keys];

        public bool Exists(string databaseName) => Saved.ContainsKey(databaseName);

        public Task SaveAsync(string databaseName, DatabasePackage package, CancellationToken cancellationToken = default)
        {
            Saved[databaseName] = package;
            return Task.CompletedTask;
        }

        public Task<byte[]?> ReadFileAsync(string databaseName, string fileName, CancellationToken cancellationToken = default) =>
            Task.FromResult<byte[]?>(null);

        public Task EnsureDatabaseFileAsync(string databaseName, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
