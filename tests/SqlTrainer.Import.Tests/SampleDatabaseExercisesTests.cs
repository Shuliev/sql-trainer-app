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
}
