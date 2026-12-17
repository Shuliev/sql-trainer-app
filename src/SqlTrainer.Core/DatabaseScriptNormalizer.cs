using System.Text;
using System.Text.RegularExpressions;

namespace SqlTrainer.Core;

/// <summary>
/// Rewrites the header of <c>datenbank.sql</c> to the specification: everything before the first
/// <c>CREATE TABLE</c> is replaced by <c>PRAGMA foreign_keys = ON;</c> and a <c>DROP TABLE IF EXISTS</c>
/// for every created table. Text columns get <c>COLLATE NOCASE</c> like MySQL's default comparison. MySQL-style <c>AUTO_INCREMENT</c> keys, <c>UNIQUE KEY</c>, <c>INSERT IGNORE</c>, "double-quoted strings" and table options like <c>ENGINE=InnoDB</c> are converted to SQLite's.
/// </summary>
public static partial class DatabaseScriptNormalizer
{
    [GeneratedRegex(@"^[ \t]*CREATE[ \t]+TABLE\b", RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex FirstCreateTable();

    [GeneratedRegex(
        @"^[ \t]*CREATE[ \t]+TABLE[ \t]+(?:IF[ \t]+NOT[ \t]+EXISTS[ \t]+)?(?<name>""[^""]+""|`[^`]+`|\[[^\]]+\]|[\w.]+)",
        RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex CreateTableName();

    [GeneratedRegex(@"(?=^[ \t]*CREATE[ \t]+TABLE\b)", RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex TableStart();

    // MySQL column such as "id INT NOT NULL AUTO_INCREMENT [PRIMARY KEY]".
    [GeneratedRegex(
        @"(?<indent>(?<=^|[(,])[ \t]*)(?<col>""[^""]+""|`[^`]+`|\w+)[ \t]+INT(?:EGER)?\b(?:\([ \t]*\d+[ \t]*\))?[^,\r\n()]*?\bAUTO_INCREMENT\b[^,\r\n();]*",
        RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex AutoIncrementColumn();

    // MySQL "UNIQUE KEY name (cols)" is "UNIQUE (cols)" in SQLite.
    [GeneratedRegex(@"\bUNIQUE[ \t]+(?:KEY|INDEX)[ \t]+(?:""[^""]+""|`[^`]+`|\w+)[ \t]*\(", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MySqlUniqueKey();

    // MySQL table options after the closing parenthesis, e.g. ") ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;".
    [GeneratedRegex(@"\G[ \t]*(?:ENGINE|DEFAULT|CHARSET|CHARACTER|COLLATE|AUTO_INCREMENT|ROW_FORMAT|COMMENT)\b[^;]*;", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MySqlTableOptions();

    // Only options that follow the parenthesis closing a CREATE TABLE column list are removed.
    private static string StripTableOptions(string body)
    {
        var masked = MySqlScriptSyntax.MaskCommentsAndStrings(body);
        var result = new StringBuilder(body.Length);
        var copied = 0;
        foreach (Match start in CreateTableName().Matches(body))
        {
            if (!IsCode(masked, start) || start.Index < copied)
            {
                continue;
            }

            var open = masked.IndexOf('(', start.Index + start.Length);
            if (open < 0)
            {
                continue;
            }

            var depth = 0;
            var close = -1;
            for (var i = open; i < masked.Length && close < 0; i++)
            {
                if (masked[i] == '(')
                {
                    depth++;
                }
                else if (masked[i] == ')' && --depth == 0)
                {
                    close = i;
                }
            }

            if (close < 0)
            {
                continue;
            }

            var options = MySqlTableOptions().Match(body, close + 1);
            if (options.Success)
            {
                result.Append(body, copied, close + 1 - copied).Append(';');
                copied = options.Index + options.Length;
            }
        }

        return result.Append(body, copied, body.Length - copied).ToString();
    }

    /// <summary>
    /// SQLite only auto-assigns "INTEGER PRIMARY KEY" columns. MySQL's <c>AUTO_INCREMENT</c> is a syntax error there
    /// and, without it, the key would stay NULL and break every foreign key that references it. A separate
    /// <c>PRIMARY KEY (col)</c> constraint is folded into the column since SQLite needs it inline.
    /// </summary>
    private static string ConvertAutoIncrement(string table)
    {
        var converted = new List<string>();
        var result = AutoIncrementColumn().Replace(table, match =>
        {
            converted.Add(match.Groups["col"].Value);
            return $"{match.Groups["indent"].Value}{match.Groups["col"].Value} INTEGER PRIMARY KEY AUTOINCREMENT";
        });

        foreach (var column in converted)
        {
            var separateKey = new Regex(
                $@",\s*PRIMARY\s+KEY\s*\(\s*{Regex.Escape(column)}\s*\)",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
                TimeSpan.FromSeconds(1));
            result = separateKey.Replace(result, string.Empty, 1);
        }
        return result;
    }

    // Ignores matches that lie inside block/line comments or string literals.
    private static Match? FirstCodeMatch(Regex regex, string script)
    {
        var masked = MySqlScriptSyntax.MaskCommentsAndStrings(script);
        foreach (Match match in regex.Matches(script))
        {
            if (IsCode(masked, match))
            {
                return match;
            }
        }
        return null;
    }

    private static bool IsCode(string masked, Match match) =>
        !masked.AsSpan(match.Index, match.Length).IsWhiteSpace();

    // Start of a column definition with a text type: "name VARCHAR(100)", "name TEXT", "name CHAR(5)" ...
    [GeneratedRegex(
        @"\G\s*(?:""[^""]+""|`[^`]+`|\[[^\]]+\]|\w+)\s+\w*(?:CHAR|TEXT|CLOB)\w*(?:\s+VARYING)?(?:\s*\(\s*\d+\s*\))?",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TextColumnStart();

    [GeneratedRegex(@"\bCOLLATE\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CollateKeyword();

    private const string _noCase = " COLLATE NOCASE";

    /// <summary>
    /// MySQL compares text case-insensitively ('abc' = 'ABC'), SQLite by default case-sensitively. Every text column
    /// without its own <c>COLLATE</c> gets <c>COLLATE NOCASE</c>, so =, GROUP BY, DISTINCT and ORDER BY behave as in MySQL.
    /// NOCASE only folds ASCII letters. Running it twice changes nothing.
    /// </summary>
    private static string AddNoCaseCollation(string body)
    {
        var masked = MySqlScriptSyntax.MaskCommentsAndStrings(body);
        var insertAt = new List<int>();

        foreach (Match table in CreateTableName().Matches(body))
        {
            if (!IsCode(masked, table))
            {
                continue;
            }

            var open = masked.IndexOf('(', table.Index + table.Length);
            if (open < 0)
            {
                continue;
            }

            // Walk the column list; segments end at a comma on the first level or at the closing parenthesis.
            var depth = 0;
            var segmentStart = open + 1;
            for (var i = open; i < masked.Length; i++)
            {
                var c = masked[i];
                if (c == '(')
                {
                    depth++;
                }
                else if (c == ')' && --depth == 0)
                {
                    CollectTextColumn(body, masked, segmentStart, i, insertAt);
                    break;
                }
                else if (c == ',' && depth == 1)
                {
                    CollectTextColumn(body, masked, segmentStart, i, insertAt);
                    segmentStart = i + 1;
                }
            }
        }

        var result = new StringBuilder(body);
        foreach (var position in insertAt.Distinct().OrderByDescending(p => p))
        {
            result.Insert(position, _noCase);
        }
        return result.ToString();
    }

    // The column name is read from the original text (masking blanks quoted names); COLLATE is looked for in code only.
    private static void CollectTextColumn(string body, string masked, int start, int end, List<int> insertAt)
    {
        var match = TextColumnStart().Match(body, start);
        if (match.Success && match.Index == start && match.Index + match.Length <= end
            && !CollateKeyword().IsMatch(masked.AsSpan(start, end - start)))
        {
            insertAt.Add(match.Index + match.Length);
        }
    }

    /// <summary>Returns the script unchanged if it contains no <c>CREATE TABLE</c>.</summary>
    /// <exception cref="InvalidDatabasePackageException">The script uses MySQL features that SQLite can't run (stored routines, ENUM, ...).</exception>
    public static string Normalize(string script)
    {
        ArgumentNullException.ThrowIfNull(script);

        var first = FirstCodeMatch(FirstCreateTable(), script);
        if (first is null)
        {
            return script;
        }

        var body = script[first.Index..];
        MySqlScriptSyntax.ThrowIfUnsupported(body);
        body = MySqlScriptSyntax.ConvertDoubleQuotedStrings(body);
        body = MySqlScriptSyntax.ConvertInsertIgnore(body);
        body = string.Concat(TableStart().Split(body).Select(ConvertAutoIncrement));
        body = MySqlUniqueKey().Replace(body, "UNIQUE (");
        body = StripTableOptions(body);
        body = AddNoCaseCollation(body);
        var header = new StringBuilder("PRAGMA foreign_keys = ON;\n\n");
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var maskedBody = MySqlScriptSyntax.MaskCommentsAndStrings(body);
        foreach (Match match in CreateTableName().Matches(body))
        {
            if (!IsCode(maskedBody, match))
            {
                continue;
            }
            var name = match.Groups["name"].Value;
            if (seen.Add(name))
            {
                header.Append("DROP TABLE IF EXISTS ").Append(name).Append(";\n");
            }
        }

        return header.Append('\n').Append(body).ToString();
    }
}
