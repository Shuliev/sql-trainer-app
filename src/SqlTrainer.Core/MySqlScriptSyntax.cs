using System.Text;
using System.Text.RegularExpressions;

namespace SqlTrainer.Core;

/// <summary>Detects MySQL features that SQLite can't run and converts the ones that map cleanly.</summary>
internal static partial class MySqlScriptSyntax
{
    private static readonly (Regex Pattern, string Message)[] _unsupported =
    [
        (Delimiter(), "DELIMITER wird nicht unterstützt (SQLite kennt keine gespeicherten Prozeduren und Funktionen)."),
        (StoredRoutine(), "CREATE PROCEDURE/FUNCTION/EVENT wird nicht unterstützt (SQLite kennt keine gespeicherten Routinen)."),
        (EnumType(), "Der Spaltentyp ENUM wird nicht unterstützt. Verwende VARCHAR mit einer CHECK-Bedingung, z. B. CHECK (spalte IN ('a', 'b'))."),
        (AlterAddConstraint(), "ALTER TABLE ... ADD CONSTRAINT/FOREIGN KEY wird nicht unterstützt. Definiere Schlüssel direkt in CREATE TABLE."),
    ];

    [GeneratedRegex(@"^[ \t]*DELIMITER\b", RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex Delimiter();

    [GeneratedRegex(@"\bCREATE\s+(?:DEFINER\s*=\s*\S+\s+)?(?:PROCEDURE|FUNCTION|EVENT)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex StoredRoutine();

    [GeneratedRegex(@"\bENUM\s*\(", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EnumType();

    [GeneratedRegex(@"\bALTER\s+TABLE\b[^;]*?\bADD\s+(?:CONSTRAINT|FOREIGN\s+KEY)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AlterAddConstraint();

    [GeneratedRegex(@"\bINSERT[ \t\r\n]+IGNORE\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex InsertIgnore();

    /// <summary>Throws for the first unsupported feature found outside of comments and string literals.</summary>
    public static void ThrowIfUnsupported(string script)
    {
        var code = MaskCommentsAndStrings(script);
        foreach (var (pattern, message) in _unsupported)
        {
            if (pattern.IsMatch(code))
            {
                throw new InvalidDatabasePackageException(message);
            }
        }
    }

    public static string ConvertInsertIgnore(string script)
    {
        var result = new StringBuilder(script.Length);
        var copied = 0;
        foreach (Match match in InsertIgnore().Matches(MaskCommentsAndStrings(script)))
        {
            result.Append(script, copied, match.Index - copied).Append("INSERT OR IGNORE");
            copied = match.Index + match.Length;
        }

        return result.Append(script, copied, script.Length - copied).ToString();
    }

    /// <summary>Same length as <paramref name="script"/>, with comments and quoted text blanked out.</summary>
    public static string MaskCommentsAndStrings(string script)
    {
        var masked = new StringBuilder(script);
        var i = 0;
        while (i < script.Length)
        {
            var end = SkipNonCode(script, i);
            if (end == i)
            {
                i++;
                continue;
            }
            for (var k = i; k < end; k++)
            {
                if (script[k] is not ('\n' or '\r'))
                {
                    masked[k] = ' ';
                }
            }
            i = end;
        }
        return masked.ToString();
    }

    /// <summary>
    /// MySQL treats "text" as a string; SQLite (as built into this app) only accepts 'text' and reads "x" as an
    /// identifier. A double-quoted token is converted to a string only where a value is expected (after VALUES,
    /// inside IN (...), after DEFAULT, LIKE or a comparison operator); everywhere else it stays an identifier.
    /// After LIKE or a comparison operator, a token naming a column declared in the script stays an identifier.
    /// </summary>
    public static string ConvertDoubleQuotedStrings(string script)
    {
        var result = new StringBuilder(script.Length);
        var columns = CollectColumnNames(script);
        var previous = string.Empty;
        var inValues = false;
        var depth = 0;
        var pendingIn = false;
        var valueDepths = new Stack<int>();
        var i = 0;

        while (i < script.Length)
        {
            var c = script[i];
            if (c == '"')
            {
                var (content, end) = ReadDoubleQuoted(script, i);
                var isValue = inValues || valueDepths.Count > 0 || previous is "DEFAULT"
                    || (previous is "=" or "<" or ">" or "!" or "LIKE" && !columns.Contains(content));
                result.Append(isValue ? $"'{content.Replace("'", "''", StringComparison.Ordinal)}'" : script[i..end]);
                previous = "str";
                i = end;
                continue;
            }

            var skipEnd = SkipNonCode(script, i);
            if (skipEnd > i)
            {
                result.Append(script, i, skipEnd - i);
                previous = "str";
                i = skipEnd;
                continue;
            }

            if (char.IsLetter(c) || c == '_')
            {
                var start = i;
                while (i < script.Length && (char.IsLetterOrDigit(script[i]) || script[i] == '_'))
                {
                    i++;
                }
                previous = script[start..i].ToUpperInvariant();
                inValues |= previous == "VALUES";
                pendingIn = previous == "IN";
                result.Append(script, start, i - start);
                continue;
            }

            switch (c)
            {
                case '(':
                    depth++;
                    if (pendingIn)
                    {
                        valueDepths.Push(depth);
                    }
                    pendingIn = false;
                    previous = "(";
                    break;
                case ')':
                    if (valueDepths.Count > 0 && valueDepths.Peek() == depth)
                    {
                        valueDepths.Pop();
                    }
                    depth = Math.Max(0, depth - 1);
                    previous = ")";
                    break;
                case ';':
                    (inValues, depth, pendingIn, previous) = (false, 0, false, string.Empty);
                    valueDepths.Clear();
                    break;
                case not (' ' or '\t' or '\r' or '\n'):
                    previous = c.ToString();
                    break;
            }
            result.Append(c);
            i++;
        }
        return result.ToString();
    }

    [GeneratedRegex(@"\bCREATE\s+TABLE\b[^;]*;?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CreateTableStatement();

    [GeneratedRegex(
        @"(?<=[(,]\s*)(?<name>""[^""]+""|`[^`]+`|\w+)\s+(?!(?:PRIMARY|FOREIGN|UNIQUE|KEY|CONSTRAINT|CHECK|INDEX)\b)[A-Za-z]",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ColumnDefinition();

    private static HashSet<string> CollectColumnNames(string script)
    {
        var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var masked = MaskCommentsAndStrings(script);
        foreach (Match table in CreateTableStatement().Matches(masked))
        {
            foreach (Match column in ColumnDefinition().Matches(script.Substring(table.Index, table.Length)))
            {
                columns.Add(column.Groups["name"].Value.Trim('"', '`'));
            }
        }
        return columns;
    }

    /// <summary>Returns the end of the comment or single-quoted/backtick/bracket token starting at <paramref name="i"/>, or <paramref name="i"/> if there is none.</summary>
    private static int SkipNonCode(string s, int i)
    {
        var c = s[i];
        if (c == '-' && i + 1 < s.Length && s[i + 1] == '-')
        {
            var eol = s.IndexOf('\n', i);
            return eol < 0 ? s.Length : eol;
        }
        if (c == '/' && i + 1 < s.Length && s[i + 1] == '*')
        {
            var close = s.IndexOf("*/", i + 2, StringComparison.Ordinal);
            return close < 0 ? s.Length : close + 2;
        }
        if (c == '"')
        {
            return ReadDoubleQuoted(s, i).End;
        }
        if (c is '\'' or '`')
        {
            var j = i + 1;
            while (j < s.Length)
            {
                if (s[j] == c)
                {
                    if (j + 1 < s.Length && s[j + 1] == c)
                    {
                        j += 2;
                        continue;
                    }
                    return j + 1;
                }
                j++;
            }
            return s.Length;
        }
        if (c == '[')
        {
            var close = s.IndexOf(']', i + 1);
            return close < 0 ? i : close + 1;
        }
        return i;
    }

    /// <summary>Reads "..." with <c>""</c> and <c>\"</c> escapes; returns the unescaped content.</summary>
    private static (string Content, int End) ReadDoubleQuoted(string s, int start)
    {
        var content = new StringBuilder();
        var j = start + 1;
        while (j < s.Length)
        {
            if (s[j] == '\\' && j + 1 < s.Length && s[j + 1] == '"')
            {
                content.Append('"');
                j += 2;
            }
            else if (s[j] == '"')
            {
                if (j + 1 < s.Length && s[j + 1] == '"')
                {
                    content.Append('"');
                    j += 2;
                    continue;
                }
                return (content.ToString(), j + 1);
            }
            else
            {
                content.Append(s[j]);
                j++;
            }
        }
        return (content.ToString(), s.Length);
    }
}
