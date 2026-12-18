using SqlTrainer.Application;
using SqlTrainer.Core;
using SqlTrainer.Core.Models;

namespace SqlTrainer.UI.ViewModels;

/// <summary>State of the topic selection of one database: scenario, ER diagram and the topics from <c>aufgaben.txt</c>.</summary>
public sealed class TaskTypeSelectViewModel(ExerciseService exercises) : ViewModelBase
{
    private int _loadVersion;

    public bool IsLoading { get; private set; } = true;

    public bool IsNotFound { get; private set; }

    public string? ErrorMessage { get; private set; }

    public DatabaseOverview? Overview { get; private set; }

    /// <summary>ER diagram as <c>data:</c> URL; <c>null</c> if the file is missing.</summary>
    public string? ErDiagramUrl { get; private set; }

    public bool ShowErDiagram { get; private set; }

    public async Task LoadAsync(string databaseName, CancellationToken cancellationToken = default)
    {
        var version = ++_loadVersion;
        IsLoading = true;
        IsNotFound = false;
        ErrorMessage = null;
        ShowErDiagram = false;
        NotifyStateChanged();

        DatabaseOverview? overview = null;
        string? diagramUrl = null;
        string? error = null;
        try
        {
            overview = await exercises.GetOverviewAsync(databaseName, cancellationToken);
            if (overview is not null)
            {
                var bytes = await exercises.GetErDiagramAsync(databaseName, cancellationToken);
                diagramUrl = bytes is null ? null : "data:image/png;base64," + Convert.ToBase64String(bytes);
            }
        }
        catch (InvalidDatabasePackageException ex)
        {
            error = ex.Message;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            error = $"Die Datenbank konnte nicht gelesen werden: {ex.Message}";
        }

        if (version != _loadVersion)
        {
            return;
        }

        Overview = overview;
        ErDiagramUrl = diagramUrl;
        ErrorMessage = error;
        IsNotFound = overview is null && error is null;
        IsLoading = false;
        NotifyStateChanged();
    }

    public void OpenErDiagram()
    {
        ShowErDiagram = true;
        NotifyStateChanged();
    }

    public void CloseErDiagram()
    {
        ShowErDiagram = false;
        NotifyStateChanged();
    }

    /// <summary>URL of the first exercise of a topic.</summary>
    public static string GetTopicUrl(string databaseName, TopicSummary topic)
    {
        ArgumentNullException.ThrowIfNull(topic);
        return $"tasks/{Uri.EscapeDataString(databaseName)}/{TopicNames.GetKey(topic.Topic)}/{topic.FirstNumber}";
    }

    public static string FormatExerciseCount(int count) => count == 1 ? "1 Aufgabe" : $"{count} Aufgaben";

    /// <summary>Short explanation under the topic name for the topics of the original format; <c>null</c> for custom topics.</summary>
    public static string? GetTopicDescription(string topic) => TopicNames.GetKey(topic) switch
    {
        "select" => "Daten auswählen und filtern",
        "aggregat" => "COUNT, SUM, AVG, MIN und MAX",
        "join" => "Tabellen miteinander verknüpfen",
        "gruppierung" => "Datensätze sinnvoll gruppieren",
        "subselect" => "Abfragen ineinander verschachteln",
        _ => null,
    };
}
