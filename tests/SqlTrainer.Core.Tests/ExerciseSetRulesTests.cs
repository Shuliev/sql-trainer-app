using SqlTrainer.Core.Models;

namespace SqlTrainer.Core.Tests;

public class ExerciseSetRulesTests
{
    [Fact]
    public void ValidSetHasNoErrors() =>
        Assert.Empty(DatabasePackageFormat.GetExerciseSetErrors(ValidSet()));

    [Fact]
    public void TooFewExercisesAreReported()
    {
        var errors = DatabasePackageFormat.GetExerciseSetErrors(ValidSet().Take(24).ToList());

        Assert.Contains(errors, e => e.Contains("genau 25 Aufgaben", StringComparison.Ordinal) && e.Contains("24", StringComparison.Ordinal));
    }

    [Fact]
    public void TooManyExercisesAreReported()
    {
        var errors = DatabasePackageFormat.GetExerciseSetErrors([.. ValidSet(), new ExerciseDefinition(26, Topic.Select, "Text", "Tipp", "SELECT 1;")]);

        Assert.Contains(errors, e => e.Contains("genau 25 Aufgaben", StringComparison.Ordinal) && e.Contains("26", StringComparison.Ordinal));
    }

    [Fact]
    public void WrongNumberPerTopicIsReported()
    {
        // Still 25 exercises, but six JOIN and four GRUPPIERUNG.
        var set = ValidSet().Select(e => e.Number == 20 && e.Topic == Topic.Grouping ? e with { Topic = Topic.Join } : e).ToList();

        var errors = DatabasePackageFormat.GetExerciseSetErrors(set);

        Assert.Contains(errors, e => e.Contains("JOIN", StringComparison.Ordinal) && e.Contains("gefunden wurden 6", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("GRUPPIERUNG", StringComparison.Ordinal) && e.Contains("gefunden wurden 4", StringComparison.Ordinal));
        Assert.DoesNotContain(errors, e => e.Contains("genau 25 Aufgaben", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(26)]
    [InlineData(-3)]
    public void NumberOutsideOneToTwentyFiveIsReported(int number)
    {
        var set = ValidSet().Select(e => e.Number == 7 ? e with { Number = number } : e).ToList();

        var errors = DatabasePackageFormat.GetExerciseSetErrors(set);

        Assert.Contains(errors, e => e.Contains($"Aufgabe {number}:", StringComparison.Ordinal) && e.Contains("zwischen 1 und 25", StringComparison.Ordinal));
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
        var set = ValidSet().Take(20).Select(e => e.Number == 1 ? e with { Hint = "" } : e).ToList();

        var errors = DatabasePackageFormat.GetExerciseSetErrors(set);

        Assert.Contains(errors, e => e.Contains("genau 25 Aufgaben", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("Themenbereich", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("Hilfestellung", StringComparison.Ordinal));
    }

    [Fact]
    public void NullIsRejected() =>
        Assert.Throws<ArgumentNullException>(() => DatabasePackageFormat.GetExerciseSetErrors(null!));

    /// <summary>25 exercises: numbers 1-25, five per topic.</summary>
    internal static List<ExerciseDefinition> ValidSet() =>
        Enumerable.Range(1, 25)
            .Select(number => new ExerciseDefinition(number, (Topic)((number - 1) / 5), $"Aufgabe {number}", $"Tipp {number}", $"SELECT {number};"))
            .ToList();
}
