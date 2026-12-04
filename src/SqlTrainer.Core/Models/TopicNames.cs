using System.Text;

namespace SqlTrainer.Core.Models;

/// <summary>
/// Topics ("Themenbereich") are free text in <c>aufgaben.txt</c>, so lecturers can add their own.
/// This class derives the display name and the URL key from the text; see Draft Importformat.md.
/// </summary>
public static class TopicNames
{
    private const string _fallbackKey = "thema";

    // Short keys of the original format keep their friendly display names.
    private static readonly Dictionary<string, string> _legacyDisplayNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["AGGREGAT"] = "Aggregatfunktionen",
        ["GRUPPIERUNG"] = "GROUP BY",
        ["SUBSELECT"] = "Subselects",
    };

    /// <summary>Trims the text and collapses inner whitespace.</summary>
    public static string Normalize(string? topic) =>
        string.Join(' ', (topic ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    public static string GetDisplayName(string topic)
    {
        var normalized = Normalize(topic);
        return _legacyDisplayNames.GetValueOrDefault(normalized, normalized);
    }

    /// <summary>
    /// URL-safe key of a topic, e.g. "SELECT-Anweisung" becomes "select-anweisung". Ignores case and punctuation,
    /// and is idempotent, so a key taken from a URL can be compared with the key of a topic text.
    /// </summary>
    public static string GetKey(string? topic)
    {
        var key = new StringBuilder();
        var pendingSeparator = false;
        foreach (var c in Normalize(topic))
        {
            if (char.IsLetterOrDigit(c))
            {
                if (pendingSeparator && key.Length > 0)
                {
                    key.Append('-');
                }
                key.Append(char.ToLowerInvariant(c));
                pendingSeparator = false;
            }
            else
            {
                pendingSeparator = true;
            }
        }

        return key.Length > 0 ? key.ToString() : _fallbackKey;
    }

    public static bool AreSame(string? first, string? second) => GetKey(first) == GetKey(second);
}
