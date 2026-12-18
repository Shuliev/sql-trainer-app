namespace SqlTrainer.Core.Models;

/// <summary>Rules of the import package format (see docs/Konzept Architektur/Draft Importformat.md).</summary>
public static class DatabasePackageFormat
{
    /// <summary>Upper limit for the uploaded ZIP and for its unpacked contents.</summary>
    public const long MaxPackageBytes = 50 * 1024 * 1024;

    public static IReadOnlyList<string> RequiredFiles { get; } =
        ["beschreibung.txt", "er_diagramm.png", "datenbank.sql", "aufgaben.txt"];

    /// <summary>
    /// Rules for the exercises of a package that go beyond the file syntax (which the parser checks):
    /// <c>Nr</c> is at least 1 and every exercise has a hint. The number of exercises and the topics are free.
    /// Returns all violations; empty if the exercises are fine.
    /// </summary>
    public static IReadOnlyList<string> GetExerciseSetErrors(IReadOnlyList<ExerciseDefinition> exercises)
    {
        ArgumentNullException.ThrowIfNull(exercises);

        var errors = new List<string>();

        foreach (var exercise in exercises.Where(e => e.Number < 1))
        {
            errors.Add($"Aufgabe {exercise.Number}: Die Aufgabennummer muss mindestens 1 sein.");
        }

        foreach (var exercise in exercises.Where(e => string.IsNullOrWhiteSpace(e.Hint)))
        {
            errors.Add($"Aufgabe {exercise.Number}: Die Hilfestellung darf nicht leer sein.");
        }

        return errors;
    }

    /// <summary>Derives the database name from the uploaded file name, e.g. "Name_der_Datenbank.zip" → "Name_der_Datenbank".</summary>
    public static string GetDatabaseName(string zipFileName)
    {
        ArgumentNullException.ThrowIfNull(zipFileName);

        var name = Path.GetFileNameWithoutExtension(zipFileName);
        foreach (var c in Path.GetInvalidFileNameChars())
        {
            name = name.Replace(c, '_');
        }
        return name.Trim().Trim('.');
    }
}
