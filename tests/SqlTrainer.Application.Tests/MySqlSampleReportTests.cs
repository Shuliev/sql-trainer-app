using System.IO.Compression;
using Xunit.Abstractions;

namespace SqlTrainer.Application.Tests;

/// <summary>Skipped unless the environment variable <c>SQLTRAINER_MYSQL_SAMPLES</c> names a folder with package ZIPs.</summary>
public sealed class MySqlSamplesFactAttribute : FactAttribute
{
    public MySqlSamplesFactAttribute()
    {
        if (!Directory.Exists(MySqlSampleReportTests.SamplesFolder))
        {
            Skip = $"Set {MySqlSampleReportTests.EnvironmentVariable} to a folder with customer package ZIPs to run this report.";
        }
    }
}

public sealed class MySqlSampleReportTests(ITestOutputHelper output) : IDisposable
{
    public const string EnvironmentVariable = "SQLTRAINER_MYSQL_SAMPLES";

    private readonly string _zipFolder = Path.Combine(Path.GetTempPath(), "sqltrainer-zips-" + Guid.NewGuid().ToString("N"));

    public static string? SamplesFolder => Environment.GetEnvironmentVariable(EnvironmentVariable);

    public void Dispose()
    {
        if (Directory.Exists(_zipFolder))
        {
            Directory.Delete(_zipFolder, recursive: true);
        }
    }

    /// <summary>Report only: it never fails because of a customer package. Do not commit customer packages.</summary>
    [MySqlSamplesFact]
    public async Task ReportOnCustomerPackages()
    {
        var summary = await MySqlSampleReport.RunAsync(SamplesFolder!, output.WriteLine);

        Assert.True(summary.Solutions >= 0);
    }

    /// <summary>Checks the tool itself with the five bundled packages, zipped like a customer would.</summary>
    [Fact]
    public async Task ReportOnBundledPackagesFindsAllSolutionsRunnable()
    {
        Directory.CreateDirectory(_zipFolder);
        var bundled = FindBundledDatabases();
        foreach (var folder in bundled)
        {
            ZipFile.CreateFromDirectory(folder, Path.Combine(_zipFolder, Path.GetFileName(folder) + ".zip"));
        }

        var summary = await MySqlSampleReport.RunAsync(_zipFolder, output.WriteLine);

        Assert.Equal(bundled.Count, summary.Packages);
        Assert.Equal(0, summary.PackagesNotImported);
        Assert.Equal(bundled.Count * 25, summary.Solutions);
        Assert.Equal(summary.Solutions, summary.Passed);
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
