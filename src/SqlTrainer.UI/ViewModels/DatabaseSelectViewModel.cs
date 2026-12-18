using SqlTrainer.Application;

namespace SqlTrainer.UI.ViewModels;

/// <summary>State of the start screen: the stored practice databases and the search text.</summary>
public sealed class DatabaseSelectViewModel(ExerciseService exercises) : ViewModelBase
{
    public bool IsLoading { get; private set; } = true;

    public string? ErrorMessage { get; private set; }

    public IReadOnlyList<DatabaseSummary> Databases { get; private set; } = [];

    public string SearchText { get; set; } = string.Empty;

    /// <summary>Databases whose name or description contains <see cref="SearchText"/>.</summary>
    public IReadOnlyList<DatabaseSummary> FilteredDatabases
    {
        get
        {
            var search = SearchText.Trim();
            return [.. Databases.Where(database =>
                GetDisplayName(database.Name).Contains(search, StringComparison.OrdinalIgnoreCase)
                || database.Description.Contains(search, StringComparison.OrdinalIgnoreCase))];
        }
    }

    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        IsLoading = true;
        ErrorMessage = null;
        SearchText = string.Empty;
        NotifyStateChanged();
        try
        {
            Databases = await exercises.ListDatabasesAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Databases = [];
            ErrorMessage = $"Die Datenbanken konnten nicht gelesen werden: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
            NotifyStateChanged();
        }
    }

    /// <summary>Folder name for display; "_" becomes a space (see Draft Importformat.md).</summary>
    public static string GetDisplayName(string databaseName)
    {
        ArgumentNullException.ThrowIfNull(databaseName);
        return databaseName.Replace('_', ' ');
    }

    /// <summary>"1 Datenbank" / "5 Datenbanken".</summary>
    public static string FormatCount(int count) => count == 1 ? "1 Datenbank" : $"{count} Datenbanken";
}
