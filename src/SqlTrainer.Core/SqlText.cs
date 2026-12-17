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

    /// <summary>
    /// True if the SQL contains a <c>/</c> outside of comments and string literals, i.e. a division. SQLite divides
    /// integers as integers (5 / 2 = 2), MySQL does not (2.5).
    /// </summary>
    public static bool ContainsDivision(string sql)
    {
        ArgumentNullException.ThrowIfNull(sql);

        return MySqlScriptSyntax.MaskCommentsAndStrings(sql).Contains('/', StringComparison.Ordinal);
    }

    [GeneratedRegex(@"\border\s+by\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OrderByPattern();
}
