using Microsoft.Extensions.Logging.Abstractions;
using SqlTrainer.Core;
using SqlTrainer.Execution;
using SqlTrainer.Import;
using SqlTrainer.Storage;

namespace SqlTrainer.Application.Tests;

/// <summary>Real store, parser, SQLite executor and comparer on a copy of the bundled sample databases.</summary>
public sealed class SampleSolutionsIntegrationTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "sqltrainer-samples-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public async Task EverySampleSolutionOfEveryBundledDatabaseIsCorrectAgainstItself()
    {
        var sources = FindBundledDatabases();
        Assert.NotEmpty(sources);

        var store = new FileSystemDatabasePackageStore(_directory, NullLogger<FileSystemDatabasePackageStore>.Instance);
        foreach (var source in sources)
        {
            // Copy the package files only (no datenbank.db), like the bundled folders: the service must create the file itself.
            var target = Path.Combine(_directory, Path.GetFileName(source));
            Directory.CreateDirectory(target);
            foreach (var file in Directory.GetFiles(source).Where(f => !f.EndsWith(".db", StringComparison.OrdinalIgnoreCase)))
            {
                File.Copy(file, Path.Combine(target, Path.GetFileName(file)));
            }
        }

        var service = new ExerciseService(store, new ExerciseFileParser(), new SqliteDatabaseInspector(store), new SqliteQueryExecutor(store), new ResultSetComparer());

        var checkedCount = 0;
        foreach (var name in store.ListNames())
        {
            var exercises = new ExerciseFileParser().Parse(Utf8Text.Decode((await store.ReadFileAsync(name, "aufgaben.txt"))!, "aufgaben.txt"));
            foreach (var exercise in exercises)
            {
                var result = await service.CheckAsync(name, exercise, exercise.SampleSolution);

                Assert.True(result.IsCorrect, $"{name}, Aufgabe {exercise.Number}: {result.Reason}");
                checkedCount++;
            }
        }

        Assert.Equal(sources.Count * 25, checkedCount);
    }

    private static List<string> FindBundledDatabases()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "sql-trainer-app.slnx")))
        {
            directory = directory.Parent;
        }
        Assert.NotNull(directory);

        return [.. Directory.EnumerateDirectories(Path.Combine(directory.FullName, "src", "SqlTrainer.App", "Datenbanken"))];
    }
}
