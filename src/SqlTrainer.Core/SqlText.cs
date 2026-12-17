using System.Text.RegularExpressions;

namespace SqlTrainer.Core;

/// <summary>Small helpers for SQL text; no parsing, just the checks the app needs.</summary>
public static partial class SqlText
{
    /// <summary>
    /// True if the SQL contains <c>ORDER BY</c> (any case, any whitespace between the words). A plain text
    /// check like the one in the Spider test-suite evaluation: it also matches a subquery, a string or a
    /// comment, which only makes the comparison stricter about row order.
    /// </summary>
    public static bool ContainsOrderBy(string sql)
    {
        ArgumentNullException.ThrowIfNull(sql);

        return OrderByPattern().IsMatch(sql);
    }

    [GeneratedRegex(@"\border\s+by\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OrderByPattern();
}
