using System.Text;
using SqlTrainer.Core;
using SqlTrainer.Core.Abstractions;
using SqlTrainer.Core.Models;

namespace SqlTrainer.Application.Tests;

public class ExerciseServiceTests
{
    private static readonly ExerciseDefinition[] _exercises =
    [
        new(2, "SELECT", "B", "", "SELECT 2;"),
        new(1, "SELECT", "A", "", "SELECT 1;"),
        new(6, "AGGREGAT", "C", "", "SELECT 6;"),
        new(7, "SELECT-Anweisung", "D", "", "SELECT 7;"),
        new(8, "select-anweisung", "E", "", "SELECT 8;"),
    ];

    private readonly FakeStore _store = new();
    private readonly FakeInspector _inspector = new();
    private readonly FakeExecutor _executor = new();
    private readonly FakeComparer _comparer = new();
    private readonly ExerciseService _service;

    public ExerciseServiceTests()
    {
        _store.Files["Kino (1)/aufgaben.txt"] = Encoding.UTF8.GetBytes("aufgaben");
        _service = new ExerciseService(_store, new FakeParser(), _inspector, _executor, _comparer);
    }

    [Fact]
    public async Task GetExerciseAsyncReturnsExerciseWithTopicExercisesAndTables()
    {
        var details = await _service.GetExerciseAsync("Kino (1)", "select", 2);

        Assert.NotNull(details);
        Assert.Equal("Kino (1)", details.DatabaseName);
        Assert.Same(_exercises[0], details.Exercise);
        Assert.Equal([1, 2], details.TopicExercises.Select(e => e.Number));
        Assert.Same(_inspector.Tables, details.Tables);
        Assert.Equal("Kino (1)", _inspector.DatabaseName);
        Assert.Equal(["Kino (1)"], _store.Ensured);
        Assert.Equal(ExerciseService.SampleRowLimit, _inspector.MaxRows);
    }

    [Theory]
    [InlineData("select-anweisung")]
    [InlineData("SELECT-Anweisung")]
    public async Task GetExerciseAsyncAcceptsFreeTextTopics(string topicKey)
    {
        var details = await _service.GetExerciseAsync("Kino (1)", topicKey, 7);

        Assert.NotNull(details);
        Assert.Equal([7, 8], details.TopicExercises.Select(e => e.Number));
    }

    [Theory]
    [InlineData("Unbekannt", "select", 1)]
    [InlineData("Kino (1)", "union", 1)]
    [InlineData("Kino (1)", "select", 6)]
    [InlineData("Kino (1)", "aggregat", 99)]
    public async Task GetExerciseAsyncUnknownDatabaseTopicOrNumberReturnsNull(string databaseName, string topic, int number) =>
        Assert.Null(await _service.GetExerciseAsync(databaseName, topic, number));

    [Theory]
    [InlineData("Datenbank Kino\r\n\r\nEin Kino mit drei Sälen.\r\n\r\nTabellen:\r\n- film", "Ein Kino mit drei Sälen.")]
    [InlineData("Ein Kino mit drei Sälen.\n\nTabellen:\n- film", "Ein Kino mit drei Sälen.")]
    [InlineData("Nur ein Text", "Nur ein Text")]
    [InlineData("", "")]
    public async Task ListDatabasesAsyncReturnsScenarioAndExerciseCount(string text, string expected)
    {
        _store.Files["Kino (1)/beschreibung.txt"] = Encoding.UTF8.GetBytes(text);
        _store.Files["Kino (1)/datenbank.sql"] = Encoding.UTF8.GetBytes("CREATE TABLE film (id);");

        var summary = Assert.Single(await _service.ListDatabasesAsync());

        Assert.Equal(new DatabaseSummary("Kino (1)", expected, _exercises.Length, null), summary);
    }

    [Fact]
    public async Task ListDatabasesAsyncBrokenPackageKeepsOtherDatabases()
    {
        _store.Files["Kino (1)/beschreibung.txt"] = Encoding.UTF8.GetBytes("Kino");
        _store.Files["Kino (1)/datenbank.sql"] = Encoding.UTF8.GetBytes("CREATE TABLE film (id);");
        _store.Files["Leer/beschreibung.txt"] = Encoding.UTF8.GetBytes("Leer");

        var summaries = await _service.ListDatabasesAsync();

        Assert.Equal(2, summaries.Count);
        Assert.Null(summaries[0].Error);
        Assert.Contains("aufgaben.txt", summaries[1].Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetOverviewAsyncGroupsFreeTextTopicsByKeyInNumberOrder()
    {
        _store.Files["Kino (1)/beschreibung.txt"] = Encoding.UTF8.GetBytes("Datenbank Kino\n\nEin Kino.");

        var overview = await _service.GetOverviewAsync("Kino (1)");

        Assert.NotNull(overview);
        Assert.Equal("Ein Kino.", overview.Description);
        Assert.Equal(
            [new TopicSummary("SELECT", 2, 1), new TopicSummary("AGGREGAT", 1, 6), new TopicSummary("SELECT-Anweisung", 2, 7)],
            overview.Topics);
        Assert.Null(await _service.GetOverviewAsync("Unbekannt"));
    }

    [Fact]
    public async Task GetErDiagramAsyncReturnsStoredPng()
    {
        byte[] png = [0x89, 0x50, 0x4E, 0x47];
        _store.Files["Kino (1)/er_diagramm.png"] = png;

        Assert.Equal(png, await _service.GetErDiagramAsync("Kino (1)"));
        Assert.Null(await _service.GetErDiagramAsync("Unbekannt"));
    }

    [Fact]
    public async Task GetExerciseAsyncNonUtf8FileThrows()
    {
        _store.Files["Kino (1)/aufgaben.txt"] = [0xC3, 0x28];

        var ex = await Assert.ThrowsAsync<InvalidDatabasePackageException>(() => _service.GetExerciseAsync("Kino (1)", "select", 1));

        Assert.Contains("UTF-8", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetExerciseAsyncDatabaseFileProblemThrows()
    {
        _store.EnsureError = new InvalidDatabasePackageException("datenbank.sql konnte nicht ausgeführt werden: kaputt");

        var ex = await Assert.ThrowsAsync<InvalidDatabasePackageException>(() => _service.GetExerciseAsync("Kino (1)", "select", 1));

        Assert.Contains("datenbank.sql", ex.Message, StringComparison.Ordinal);
        Assert.Null(_inspector.DatabaseName);
    }

    [Fact]
    public async Task CheckAsyncComparesLearnerResultWithSampleSolution()
    {
        var expected = Rows("a");
        var actual = Rows("b");
        _executor.Results["SELECT 1;"] = QueryResult.Success(expected);
        _executor.Results["select 1"] = QueryResult.Success(actual);
        _comparer.Result = new CheckResult(false, "Die Werte stimmen nicht.");

        var result = await _service.CheckAsync("Kino (1)", _exercises[1], "select 1");

        Assert.Equal(_comparer.Result, result);
        Assert.Same(expected, _comparer.Expected);
        Assert.Same(actual, _comparer.Actual);
        Assert.Equal(["Kino (1)"], _store.Ensured);
        Assert.All(_executor.Databases, name => Assert.Equal("Kino (1)", name));
    }

    [Fact]
    public async Task CheckAsyncCorrectResultIsCorrect()
    {
        _executor.Results["SELECT 1;"] = QueryResult.Success(Rows("a"));
        _executor.Results["select 1"] = QueryResult.Success(Rows("a"));
        _comparer.Result = new CheckResult(true);

        Assert.True((await _service.CheckAsync("Kino (1)", _exercises[1], "select 1")).IsCorrect);
    }

    [Fact]
    public async Task CheckAsyncLearnerSqlErrorGivesDatabaseMessageAndSkipsComparison()
    {
        _executor.Results["SELEKT 1"] = QueryResult.Failure("near \"SELEKT\": syntax error");

        var result = await _service.CheckAsync("Kino (1)", _exercises[1], "SELEKT 1");

        Assert.False(result.IsCorrect);
        Assert.Equal("near \"SELEKT\": syntax error", result.Reason);
        Assert.Equal(0, _comparer.Calls);
    }

    [Fact]
    public async Task CheckAsyncBrokenSampleSolutionPointsToTheLecturer()
    {
        _executor.Results["select 1"] = QueryResult.Success(Rows("a"));
        _executor.Results["SELECT 1;"] = QueryResult.Failure("no such table: x");

        var result = await _service.CheckAsync("Kino (1)", _exercises[1], "select 1");

        Assert.False(result.IsCorrect);
        Assert.Contains("Musterlösung", result.Reason, StringComparison.Ordinal);
        Assert.DoesNotContain("no such table", result.Reason, StringComparison.Ordinal);
        Assert.Equal(0, _comparer.Calls);
    }

    [Theory]
    [InlineData("SELECT name FROM film ORDER BY name;", true)]
    [InlineData("SELECT name FROM film;", false)]
    public async Task CheckAsyncRowOrderCountsOnlyIfSampleSolutionSorts(string sampleSolution, bool orderMatters)
    {
        var exercise = new ExerciseDefinition(1, "SELECT", "A", "", sampleSolution);
        _executor.Results[sampleSolution] = QueryResult.Success(Rows("a"));
        _executor.Results["x"] = QueryResult.Success(Rows("a"));

        await _service.CheckAsync("Kino (1)", exercise, "x");

        Assert.Equal(orderMatters, _comparer.OrderMatters);
    }

    private static ResultSet Rows(string value) => new(["c"], [[value]]);

    private sealed class FakeExecutor : IQueryExecutor
    {
        public Dictionary<string, QueryResult> Results { get; } = [];

        public List<string> Databases { get; } = [];

        public Task<QueryResult> ExecuteAsync(string databaseName, string sql, CancellationToken cancellationToken = default)
        {
            Databases.Add(databaseName);
            return Task.FromResult(Results[sql]);
        }
    }

    private sealed class FakeComparer : IResultComparer
    {
        public CheckResult Result { get; set; } = new(true);

        public ResultSet? Expected { get; private set; }

        public ResultSet? Actual { get; private set; }

        public bool OrderMatters { get; private set; }

        public int Calls { get; private set; }

        public CheckResult Compare(ResultSet expected, ResultSet actual, bool orderMatters)
        {
            Calls++;
            Expected = expected;
            Actual = actual;
            OrderMatters = orderMatters;
            return Result;
        }
    }

    private sealed class FakeParser : IExerciseFileParser
    {
        public IReadOnlyList<ExerciseDefinition> Parse(string content) => _exercises;
    }

    private sealed class FakeInspector : IDatabaseInspector
    {
        public IReadOnlyList<DatabaseTable> Tables { get; } = [new("film", [], new ResultSet([], []), 0)];

        public string? DatabaseName { get; private set; }

        public int MaxRows { get; private set; }

        public Task<IReadOnlyList<DatabaseTable>> InspectAsync(string databaseName, int maxSampleRows, CancellationToken cancellationToken = default)
        {
            DatabaseName = databaseName;
            MaxRows = maxSampleRows;
            return Task.FromResult(Tables);
        }
    }

    private sealed class FakeStore : IDatabasePackageStore
    {
        public Dictionary<string, byte[]> Files { get; } = [];

        public List<string> Ensured { get; } = [];

        public Exception? EnsureError { get; set; }

        public string Location => "/fake";

        public IReadOnlyList<string> ListNames() => [.. Files.Keys.Select(key => key.Split('/')[0]).Distinct()];

        public bool Exists(string databaseName) => ListNames().Contains(databaseName);

        public Task SaveAsync(string databaseName, DatabasePackage package, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<byte[]?> ReadFileAsync(string databaseName, string fileName, CancellationToken cancellationToken = default) =>
            Task.FromResult(Files.GetValueOrDefault($"{databaseName}/{fileName}"));

        public Task EnsureDatabaseFileAsync(string databaseName, CancellationToken cancellationToken = default)
        {
            Ensured.Add(databaseName);
            return EnsureError is null ? Task.CompletedTask : Task.FromException(EnsureError);
        }
    }
}
