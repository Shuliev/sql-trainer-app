using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging.Abstractions;
using SqlTrainer.Core;
using SqlTrainer.Execution;
using SqlTrainer.Import;
using SqlTrainer.Storage;

namespace SqlTrainer.Application.Tests;

/// <summary>
/// Measuring tool: imports every ZIP package of a folder like the app does (reader, normalizer, database build) and
/// runs every sample solution through the executor. It only reports; it never throws for a bad package.
/// </summary>
internal static partial class MySqlSampleReport
{
    public sealed record Summary(int Packages, int PackagesNotImported, int Solutions, int Passed, IReadOnlyList<string> Failures);

    public static async Task<Summary> RunAsync(string packageFolder, Action<string> write)
    {
        var zips = Directory.GetFiles(packageFolder, "*.zip").Order(StringComparer.OrdinalIgnoreCase).ToList();
        var storeDirectory = Path.Combine(Path.GetTempPath(), "sqltrainer-report-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new FileSystemDatabasePackageStore(storeDirectory, NullLogger<FileSystemDatabasePackageStore>.Instance);
            var executor = new SqliteQueryExecutor(store);
            var reader = new ZipDatabasePackageReader();
            var parser = new ExerciseFileParser();

            int notImported = 0, solutions = 0, passed = 0;
            var failures = new List<string>();

            foreach (var zip in zips)
            {
                var name = Path.GetFileNameWithoutExtension(zip);
                try
                {
                    await using var stream = File.OpenRead(zip);
                    var package = await reader.ReadAsync(stream);
                    var exercises = parser.Parse(Utf8Text.Decode(package.Files["aufgaben.txt"], "aufgaben.txt"));
                    await store.SaveAsync(name, package);

                    var packagePassed = 0;
                    foreach (var exercise in exercises)
                    {
                        solutions++;
                        var result = await executor.ExecuteAsync(name, exercise.SampleSolution);
                        if (result.IsSuccess)
                        {
                            passed++;
                            packagePassed++;
                            write($"  ok     {name} #{exercise.Number}{(SqlText.ContainsDivision(exercise.SampleSolution) ? " (enthält Division)" : string.Empty)}");
                        }
                        else
                        {
                            failures.Add(result.ErrorMessage!);
                            write($"  FEHLER {name} #{exercise.Number}: {result.ErrorMessage}");
                        }
                    }
                    write($"{name}: {packagePassed}/{exercises.Count} Musterlösungen laufen");
                }
                catch (InvalidDatabasePackageException ex)
                {
                    notImported++;
                    write($"{name}: NICHT IMPORTIERBAR: {ex.Message.ReplaceLineEndings(" ")}");
                }
            }

            write($"Summe: {zips.Count} Pakete, {notImported} nicht importierbar, {passed}/{solutions} Musterlösungen laufen");
            foreach (var group in failures.GroupBy(Group).OrderByDescending(g => g.Count()))
            {
                write($"  {group.Count(),3}x {group.Key}");
            }

            return new Summary(zips.Count, notImported, solutions, passed, failures);
        }
        finally
        {
            if (Directory.Exists(storeDirectory))
            {
                Directory.Delete(storeDirectory, recursive: true);
            }
        }
    }

    // "no such function: NOW" and similar errors are grouped by their function/column name to see what is missing most often.
    private static string Group(string message) =>
        NoSuchFunction().Match(message) is { Success: true } match ? $"no such function: {match.Groups[1].Value.ToUpperInvariant()}" : message;

    [GeneratedRegex(@"no such function: (\w+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NoSuchFunction();
}
