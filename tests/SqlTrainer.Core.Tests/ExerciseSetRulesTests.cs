using SqlTrainer.Core.Models;

namespace SqlTrainer.Core.Tests;

public class ExerciseSetRulesTests
{
    [Fact]
    public void ValidSetHasNoErrors() =>
        Assert.Empty(DatabasePackageFormat.GetExerciseSetErrors(ValidSet()));

    [Fact]
    public void AnyNumberOfExercisesAndAnyTopicIsAllowed()
    {
        var set = new List<ExerciseDefinition>
        {
            new(1, "SELECT", "Text", "Tipp", "SELECT 1;"),
            new(2, "Transaktionen", "Text", "Tipp", "SELECT 2;"),
        };

        Assert.Empty(DatabasePackageFormat.GetExerciseSetErrors(set));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void NumberBelowOneIsReported(int number)
    {
        var set = ValidSet().Select(e => e.Number == 2 ? e with { Number = number } : e).ToList();

        var errors = DatabasePackageFormat.GetExerciseSetErrors(set);

        Assert.Equal($"Aufgabe {number}: Die Aufgabennummer muss mindestens 1 sein.", Assert.Single(errors));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void EmptyHintIsReported(string hint)
    {
        var set = ValidSet().Select(e => e.Number == 3 ? e with { Hint = hint } : e).ToList();

        var errors = DatabasePackageFormat.GetExerciseSetErrors(set);

        Assert.Equal("Aufgabe 3: Die Hilfestellung darf nicht leer sein.", Assert.Single(errors));
    }

    [Fact]
    public void AllViolationsAreReportedTogether()
    {
        var set = ValidSet().Select(e => e.Number switch { 1 => e with { Number = 0 }, 2 => e with { Hint = "" }, _ => e }).ToList();

        var errors = DatabasePackageFormat.GetExerciseSetErrors(set);

        Assert.Equal(2, errors.Count);
    }

    [Fact]
    public void NullIsRejected() =>
        Assert.Throws<ArgumentNullException>(() => DatabasePackageFormat.GetExerciseSetErrors(null!));

    internal static List<ExerciseDefinition> ValidSet() =>
        Enumerable.Range(1, 3)
            .Select(number => new ExerciseDefinition(number, "SELECT", $"Aufgabe {number}", $"Tipp {number}", $"SELECT {number};"))
            .ToList();
}
