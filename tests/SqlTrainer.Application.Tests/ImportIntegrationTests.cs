using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using SqlTrainer.Core;
using SqlTrainer.Core.Abstractions;
using SqlTrainer.Core.Models;
using SqlTrainer.Import;
using SqlTrainer.Storage;

namespace SqlTrainer.Application.Tests;

/// <summary>ImportAsync with the real parser and the real file-system store.</summary>
public sealed class ImportIntegrationTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "sqltrainer-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public async Task BrokenExerciseFileThrowsAndLeavesNothingInTheFolder()
    {
        var store = new FileSystemDatabasePackageStore(_directory, NullLogger<FileSystemDatabasePackageStore>.Instance);
        var service = new DatabaseManagementService(new StubReader(Package("das ist keine gültige Aufgabendatei")), store, new ExerciseFileParser());

        var exception = await Assert.ThrowsAsync<InvalidDatabasePackageException>(() => service.ImportAsync(new MemoryStream(), "Kaputt"));

        Assert.Contains("aufgaben.txt", exception.Message, StringComparison.Ordinal);
        Assert.Empty(store.ListNames());
        Assert.False(store.Exists("Kaputt"));
        Assert.Empty(Directory.EnumerateFileSystemEntries(store.Location, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task WrongExerciseCountThrowsAndLeavesNothingInTheFolder()
    {
        var store = new FileSystemDatabasePackageStore(_directory, NullLogger<FileSystemDatabasePackageStore>.Instance);
        var oneExercise = "##\n#\n1\n#\nSELECT\n#\nText\n#\nTipp\n#\nSELECT 1;\n#\n##\n";
        var service = new DatabaseManagementService(new StubReader(Package(oneExercise)), store, new ExerciseFileParser());

        var exception = await Assert.ThrowsAsync<InvalidDatabasePackageException>(() => service.ImportAsync(new MemoryStream(), "Zuwenig"));

        Assert.Contains("genau 25 Aufgaben", exception.Message, StringComparison.Ordinal);
        Assert.Empty(Directory.EnumerateFileSystemEntries(store.Location, "*", SearchOption.AllDirectories));
    }

    private static DatabasePackage Package(string exercises) => new(new Dictionary<string, byte[]>
    {
        ["beschreibung.txt"] = "Beschreibung"u8.ToArray(),
        ["er_diagramm.png"] = [0x89, 0x50, 0x4E, 0x47],
        ["datenbank.sql"] = Encoding.UTF8.GetBytes("CREATE TABLE t (id INTEGER); INSERT INTO t VALUES (1);"),
        ["aufgaben.txt"] = Encoding.UTF8.GetBytes(exercises),
    });

    private sealed class StubReader(DatabasePackage package) : IDatabasePackageReader
    {
        public Task<DatabasePackage> ReadAsync(Stream zipStream, CancellationToken cancellationToken = default) =>
            Task.FromResult(package);
    }
}
