using SqlTrainer.Core;
using SqlTrainer.Core.Models;

namespace SqlTrainer.Import.Tests;

/// <summary>The bundled sample databases must follow the rules that the import enforces.</summary>
public class SampleDatabaseExercisesTests
{
    [Fact]
    public void BundledDatabasesAreFound() =>
        Assert.NotEmpty(SampleDatabases.Files("aufgaben.txt"));

    [Fact]
    public void EveryBundledExerciseFilePassesTheImportRules()
    {
        var parser = new ExerciseFileParser();

        foreach (var file in SampleDatabases.Files("aufgaben.txt"))
        {
            var exercises = parser.Parse(Utf8Text.Decode(File.ReadAllBytes(file), "aufgaben.txt"));

            Assert.True(
                DatabasePackageFormat.GetExerciseSetErrors(exercises).Count == 0,
                $"{file}: {string.Join(" ", DatabasePackageFormat.GetExerciseSetErrors(exercises))}");
        }
    }

    [Fact]
    public void NormalizingTheBundledScriptsTwiceChangesNothing()
    {
        var files = SampleDatabases.Files("datenbank.sql");
        Assert.NotEmpty(files);

        foreach (var file in files)
        {
            var once = DatabaseScriptNormalizer.Normalize(Utf8Text.Decode(File.ReadAllBytes(file), "datenbank.sql"));

            Assert.Equal(once, DatabaseScriptNormalizer.Normalize(once));
        }
    }
}
