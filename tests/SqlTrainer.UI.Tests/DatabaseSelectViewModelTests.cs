using System.Text;
using SqlTrainer.Application;
using SqlTrainer.Core.Abstractions;
using SqlTrainer.Core.Models;
using SqlTrainer.UI.ViewModels;

namespace SqlTrainer.UI.Tests;

public class DatabaseSelectViewModelTests
{
    private readonly DatabaseSelectViewModel _viewModel =
        new(new ExerciseService(new FakeStore(), new FakeParser(), new FakeInspector(), new FakeExecutor(), new FakeComparer()));

    [Fact]
    public async Task LoadAsync_ListsDatabases()
    {
        var loadingStates = new List<bool>();
        _viewModel.OnChange += () => loadingStates.Add(_viewModel.IsLoading);

        await _viewModel.LoadAsync();

        Assert.Equal([true, false], loadingStates);
        Assert.Equal(["Kino (1)", "Online_Shop"], _viewModel.Databases.Select(d => d.Name));
        Assert.Null(_viewModel.ErrorMessage);
    }

    [Theory]
    [InlineData("", 2)]
    [InlineData(" KINO ", 1)]
    [InlineData("online shop", 1)]
    [InlineData("szenario", 2)]
    [InlineData("xyz", 0)]
    public async Task FilteredDatabases_SearchesNameAndDescription(string search, int expected)
    {
        await _viewModel.LoadAsync();

        _viewModel.SearchText = search;

        Assert.Equal(expected, _viewModel.FilteredDatabases.Count);
    }

    [Theory]
    [InlineData(0, "0 Datenbanken")]
    [InlineData(1, "1 Datenbank")]
    [InlineData(5, "5 Datenbanken")]
    public void FormatCount_UsesSingularAndPlural(int count, string expected) =>
        Assert.Equal(expected, DatabaseSelectViewModel.FormatCount(count));

    private sealed class FakeParser : IExerciseFileParser
    {
        public IReadOnlyList<ExerciseDefinition> Parse(string content) => [];
    }

    private sealed class FakeInspector : IDatabaseInspector
    {
        public Task<IReadOnlyList<DatabaseTable>> InspectAsync(string databaseName, int maxSampleRows, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class FakeExecutor : IQueryExecutor
    {
        public Task<QueryResult> ExecuteAsync(string databaseName, string sql, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class FakeComparer : IResultComparer
    {
        public CheckResult Compare(ResultSet expected, ResultSet actual, bool orderMatters) => throw new NotSupportedException();
    }

    private sealed class FakeStore : IDatabasePackageStore
    {
        public string Location => "/fake";

        public IReadOnlyList<string> ListNames() => ["Kino (1)", "Online_Shop"];

        public bool Exists(string databaseName) => ListNames().Contains(databaseName);

        public Task SaveAsync(string databaseName, DatabasePackage package, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<byte[]?> ReadFileAsync(string databaseName, string fileName, CancellationToken cancellationToken = default) =>
            Task.FromResult<byte[]?>(Encoding.UTF8.GetBytes("Ein Szenario"));

        public Task EnsureDatabaseFileAsync(string databaseName, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
