namespace SqlTrainer.Core.Models;

/// <summary>Rules of the import package format (see docs/Konzept Architektur/Draft Importformat.md).</summary>
public static class DatabasePackageFormat
{
    /// <summary>Upper limit for the uploaded ZIP and for its unpacked contents.</summary>
    public const long MaxPackageBytes = 50 * 1024 * 1024;

    public static IReadOnlyList<string> RequiredFiles { get; } =
        ["beschreibung.txt", "er_diagramm.png", "datenbank.sql", "aufgaben.txt"];

    /// <summary>A package has exactly this many exercises, numbered 1 to this number.</summary>
    public const int ExerciseCount = 25;

    /// <summary>Every topic has exactly this many exercises.</summary>
    public const int ExercisesPerTopic = 5;

    /// <summary>
    /// Rules for the exercises of a package that go beyond the file syntax (which the parser checks):
    /// the number of exercises, the number per topic, <c>Nr</c> between 1 and <see cref="ExerciseCount"/>,
    /// and a hint for every exercise. Returns all violations; empty if the exercises are fine.
    /// </summary>
    public static IReadOnlyList<string> GetExerciseSetErrors(IReadOnlyList<ExerciseDefinition> exercises)
    {
        ArgumentNullException.ThrowIfNull(exercises);

        var errors = new List<string>();

        if (exercises.Count != ExerciseCount)
        {
            errors.Add($"Es müssen genau {ExerciseCount} Aufgaben vorhanden sein, gefunden wurden {exercises.Count}.");
        }

        foreach (var topic in Enum.GetValues<Topic>())
        {
            var count = exercises.Count(e => e.Topic == topic);
            if (count != ExercisesPerTopic)
            {
                errors.Add($"Der Themenbereich {TopicNames.GetKey(topic)} braucht genau {ExercisesPerTopic} Aufgaben, gefunden wurden {count}.");
            }
        }

        foreach (var exercise in exercises.Where(e => e.Number < 1 || e.Number > ExerciseCount))
        {
            errors.Add($"Aufgabe {exercise.Number}: Die Aufgabennummer muss zwischen 1 und {ExerciseCount} liegen.");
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
