using System.Text;
using SqlTrainer.Application;
using SqlTrainer.Core;
using SqlTrainer.Core.Abstractions;
using SqlTrainer.Core.Models;
using SqlTrainer.UI.ViewModels;

namespace SqlTrainer.UI.Tests;

public class TaskViewModelTests
{
    private readonly FakeParser _parser = new();
    private readonly FakeExecutor _executor = new();
    private readonly FakeComparer _comparer = new();
    private readonly TaskViewModel _viewModel;

    public TaskViewModelTests()
    {
        var store = new FakeStore("Kino (1)");
        _viewModel = new TaskViewModel(new ExerciseService(store, _parser, new FakeInspector(), _executor, _comparer));
    }

    [Fact]
    public async Task LoadAsync_LoadsExerciseAndPosition()
    {
        var loadingStates = new List<bool>();
        _viewModel.OnChange += () => loadingStates.Add(_viewModel.IsLoading);

        await _viewModel.LoadAsync("Kino (1)", "select", 3);

        Assert.Equal([true, false], loadingStates);
        Assert.Equal(3, _viewModel.Details!.Exercise.Number);
        Assert.Equal("SELECT", _viewModel.TopicDisplayName);
        Assert.Equal(2, _viewModel.Position);
        Assert.Equal(3, _viewModel.TopicExerciseCount);
        Assert.Equal("tasks/Kino%20%281%29/select/5", _viewModel.NextExerciseUrl);
        Assert.False(_viewModel.IsNotFound);
        Assert.Null(_viewModel.ErrorMessage);
    }

    [Fact]
    public async Task LoadAsync_LastExerciseOfTopicHasNoNext()
    {
        await _viewModel.LoadAsync("Kino (1)", "SELECT", 5);

        Assert.Equal(3, _viewModel.Position);
        Assert.Null(_viewModel.NextExerciseUrl);
        Assert.Equal("tasks/Kino%20%281%29/select/3", _viewModel.PreviousExerciseUrl);
    }

    [Fact]
    public async Task LoadAsync_FirstExerciseOfTopicHasNoPrevious()
    {
        await _viewModel.LoadAsync("Kino (1)", "select", 1);

        Assert.Null(_viewModel.PreviousExerciseUrl);
        Assert.Equal("tasks/Kino%20%281%29/", _viewModel.TaskListUrl);
    }

    [Fact]
    public async Task LoadAsync_UnknownExerciseSetsNotFound()
    {
        await _viewModel.LoadAsync("Kino (1)", "join", 1);

        Assert.True(_viewModel.IsNotFound);
        Assert.Null(_viewModel.Details);
    }

    [Fact]
    public async Task LoadAsync_BrokenPackageShowsMessage()
    {
        _parser.Error = new InvalidDatabasePackageException("aufgaben.txt ist fehlerhaft");

        await _viewModel.LoadAsync("Kino (1)", "select", 1);

        Assert.Equal("aufgaben.txt ist fehlerhaft", _viewModel.ErrorMessage);
        Assert.False(_viewModel.IsNotFound);
        Assert.False(_viewModel.IsLoading);
    }

    [Fact]
    public async Task LoadAsync_ResetsEditorState()
    {
        await _viewModel.LoadAsync("Kino (1)", "select", 1);
        _viewModel.SqlQuery = "SELECT 1";
        _viewModel.ToggleHint();
        _viewModel.ToggleSolution();
        await _viewModel.CheckQueryAsync();

        await _viewModel.LoadAsync("Kino (1)", "select", 3);

        Assert.Empty(_viewModel.SqlQuery);
        Assert.False(_viewModel.ShowHint);
        Assert.False(_viewModel.ShowSolution);
        Assert.Null(_viewModel.ResultMessage);
        Assert.Null(_viewModel.IsCorrect);
    }

    [Fact]
    public async Task OpenErDiagramAsync_LoadsDiagramAsDataUrl()
    {
        await _viewModel.LoadAsync("Kino (1)", "select", 1);

        await _viewModel.OpenErDiagramAsync();

        Assert.True(_viewModel.ShowErDiagram);
        Assert.Equal("data:image/png;base64," + Convert.ToBase64String(Encoding.UTF8.GetBytes("x")), _viewModel.ErDiagramUrl);
        Assert.Null(_viewModel.ErDiagramError);

        _viewModel.CloseErDiagram();

        Assert.False(_viewModel.ShowErDiagram);
    }

    [Fact]
    public async Task OpenErDiagramAsync_WithoutExerciseDoesNothing()
    {
        await _viewModel.OpenErDiagramAsync();

        Assert.False(_viewModel.ShowErDiagram);
        Assert.Null(_viewModel.ErDiagramUrl);
    }

    [Fact]
    public async Task ClearQuery_EmptiesEditorAndResult()
    {
        await _viewModel.LoadAsync("Kino (1)", "select", 1);
        _viewModel.SqlQuery = "SELECT 1";
        await _viewModel.CheckQueryAsync();

        _viewModel.ClearQuery();

        Assert.Empty(_viewModel.SqlQuery);
        Assert.Null(_viewModel.ResultMessage);
        Assert.Null(_viewModel.IsCorrect);
    }

    [Fact]
    public async Task CheckQueryAsync_CorrectQueryShowsRichtig()
    {
        await _viewModel.LoadAsync("Kino (1)", "select", 1);
        _viewModel.SqlQuery = "SELECT 1";
        _comparer.Result = new CheckResult(true);
        var states = new List<bool>();
        _viewModel.OnChange += () => states.Add(_viewModel.IsChecking);

        await _viewModel.CheckQueryAsync();

        Assert.Equal("Richtig!", _viewModel.ResultMessage);
        Assert.True(_viewModel.IsCorrect);
        Assert.False(_viewModel.IsChecking);
        Assert.Equal([true, false], states);
        Assert.Equal(("Kino (1)", "SELECT 1"), _executor.Calls[0]);
    }

    [Fact]
    public async Task CheckQueryAsync_WrongQueryShowsReason()
    {
        await _viewModel.LoadAsync("Kino (1)", "select", 1);
        _viewModel.SqlQuery = "SELECT 2";
        _comparer.Result = new CheckResult(false, "Die Anzahl der Spalten stimmt nicht.");

        await _viewModel.CheckQueryAsync();

        Assert.Equal("Die Anzahl der Spalten stimmt nicht.", _viewModel.ResultMessage);
        Assert.False(_viewModel.IsCorrect);
    }

    [Fact]
    public async Task CheckQueryAsync_SqlErrorShowsDatabaseMessage()
    {
        await _viewModel.LoadAsync("Kino (1)", "select", 1);
        _viewModel.SqlQuery = "SELEKT";
        _executor.Failure = "near \"SELEKT\": syntax error";

        await _viewModel.CheckQueryAsync();

        Assert.Equal("near \"SELEKT\": syntax error", _viewModel.ResultMessage);
        Assert.False(_viewModel.IsCorrect);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task CheckQueryAsync_EmptyQueryDoesNotCallTheService(string query)
    {
        await _viewModel.LoadAsync("Kino (1)", "select", 1);
        _viewModel.SqlQuery = query;

        await _viewModel.CheckQueryAsync();

        Assert.Equal("Bitte gib zuerst eine SQL-Abfrage ein.", _viewModel.ResultMessage);
        Assert.Null(_viewModel.IsCorrect);
        Assert.Empty(_executor.Calls);
    }

    [Fact]
    public async Task CheckQueryAsync_WithoutExerciseDoesNothing()
    {
        _viewModel.SqlQuery = "SELECT 1";

        await _viewModel.CheckQueryAsync();

        Assert.Null(_viewModel.ResultMessage);
        Assert.Empty(_executor.Calls);
    }

    [Theory]
    [InlineData(null, "NULL")]
    [InlineData(18.5, "18.5")]
    [InlineData(42L, "42")]
    [InlineData("Kino", "Kino")]
    public void FormatValue_UsesSqlStyle(object? value, string expected) =>
        Assert.Equal(expected, TaskViewModel.FormatValue(value));

    private sealed class FakeParser : IExerciseFileParser
    {
        public Exception? Error { get; set; }

        public IReadOnlyList<ExerciseDefinition> Parse(string content) => Error is null
            ?
            [
                new(1, Topic.Select, "A", "Tipp", "SELECT 1;"),
                new(3, Topic.Select, "B", "Tipp", "SELECT 3;"),
                new(5, Topic.Select, "C", "Tipp", "SELECT 5;"),
                new(6, Topic.Aggregate, "D", "Tipp", "SELECT 6;"),
            ]
            : throw Error;
    }

    private sealed class FakeExecutor : IQueryExecutor
    {
        public List<(string Database, string Sql)> Calls { get; } = [];

        public string? Failure { get; set; }

        public Task<QueryResult> ExecuteAsync(string databaseName, string sql, CancellationToken cancellationToken = default)
        {
            Calls.Add((databaseName, sql));
            return Task.FromResult(Failure is null ? QueryResult.Success(new ResultSet(["c"], [])) : QueryResult.Failure(Failure));
        }
    }

    private sealed class FakeComparer : IResultComparer
    {
        public CheckResult Result { get; set; } = new(true);

        public CheckResult Compare(ResultSet expected, ResultSet actual, bool orderMatters) => Result;
    }

    private sealed class FakeInspector : IDatabaseInspector
    {
        public Task<IReadOnlyList<DatabaseTable>> InspectAsync(string databaseName, int maxSampleRows, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<DatabaseTable>>([]);
    }

    private sealed class FakeStore(string databaseName) : IDatabasePackageStore
    {
        public string Location => "/fake";

        public IReadOnlyList<string> ListNames() => [databaseName];

        public bool Exists(string name) => name == databaseName;

        public Task SaveAsync(string name, DatabasePackage package, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<byte[]?> ReadFileAsync(string name, string fileName, CancellationToken cancellationToken = default) =>
            Task.FromResult<byte[]?>(Exists(name) ? Encoding.UTF8.GetBytes("x") : null);

        public Task EnsureDatabaseFileAsync(string databaseName, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
