using System.Globalization;
using System.Text;
using Microsoft.Data.Sqlite;

namespace SqlTrainer.Execution;

/// <summary>
/// MySQL functions that SQLite doesn't have (or that behave differently, like <c>CONCAT</c> with NULL),
/// registered on a connection so that sample solutions written for MySQL run unchanged.
/// NULL follows MySQL: most functions return NULL if an argument is NULL.
/// </summary>
internal static class MySqlFunctions
{
    private static readonly string[] _dateFormats =
    [
        "yyyy-M-d H:m:s", "yyyy-M-d", "yyyy-M-d H:m:s.FFFFFFF", "yyyy-M-d'T'H:m:s", "yyyy-M-d'T'H:m:s.FFFFFFF",
    ];

    public static void Register(SqliteConnection connection, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(timeProvider);

        // Strings and text.
        connection.CreateFunction<string?>("CONCAT", args => Concat(args), isDeterministic: true);
        connection.CreateFunction<string?>("CONCAT_WS", args => ConcatWs(args), isDeterministic: true);
        connection.CreateFunction<string?>("LEFT", args => Left(args), isDeterministic: true);
        connection.CreateFunction<string?>("RIGHT", args => Right(args), isDeterministic: true);
        connection.CreateFunction<string?>("LCASE", args => Case("LCASE", args, upper: false), isDeterministic: true);
        connection.CreateFunction<string?>("UCASE", args => Case("UCASE", args, upper: true), isDeterministic: true);

        // Control flow and numbers.
        connection.CreateFunction<object?>("IF", args => If(args), isDeterministic: true);
        connection.CreateFunction<object?>("TRUNCATE", args => Truncate(args), isDeterministic: true);

        // Dates. NOW, CURDATE and CURTIME depend on the clock and must not be cached by SQLite.
        connection.CreateFunction<string?>("NOW", args => Now(args, timeProvider, "yyyy-MM-dd HH:mm:ss", "NOW"));
        connection.CreateFunction<string?>("CURDATE", args => Now(args, timeProvider, "yyyy-MM-dd", "CURDATE"));
        connection.CreateFunction<string?>("CURTIME", args => Now(args, timeProvider, "HH:mm:ss", "CURTIME"));
        connection.CreateFunction<long?>("YEAR", args => DatePart("YEAR", args, d => d.Year), isDeterministic: true);
        connection.CreateFunction<long?>("MONTH", args => DatePart("MONTH", args, d => d.Month), isDeterministic: true);
        connection.CreateFunction<long?>("DAY", args => DatePart("DAY", args, d => d.Day), isDeterministic: true);
        connection.CreateFunction<long?>("DAYOFMONTH", args => DatePart("DAYOFMONTH", args, d => d.Day), isDeterministic: true);
        connection.CreateFunction<long?>("HOUR", args => DatePart("HOUR", args, d => d.Hour), isDeterministic: true);
        connection.CreateFunction<long?>("MINUTE", args => DatePart("MINUTE", args, d => d.Minute), isDeterministic: true);
        connection.CreateFunction<long?>("DATEDIFF", args => DateDiff(args), isDeterministic: true);
        connection.CreateFunction<string?>("DATE_FORMAT", args => DateFormat(args), isDeterministic: true);
    }

    private static string? Concat(object?[] args)
    {
        CheckCount("CONCAT", args, 1, int.MaxValue);

        var result = new StringBuilder();
        foreach (var arg in args)
        {
            if (IsNull(arg))
            {
                return null;
            }
            result.Append(ToText(arg!));
        }
        return result.ToString();
    }

    private static string? ConcatWs(object?[] args)
    {
        CheckCount("CONCAT_WS", args, 1, int.MaxValue);

        if (IsNull(args[0]))
        {
            return null;
        }

        var separator = ToText(args[0]!);
        return string.Join(separator, args.Skip(1).Where(a => !IsNull(a)).Select(a => ToText(a!)));
    }

    private static string? Left(object?[] args)
    {
        CheckCount("LEFT", args, 2, 2);
        if (IsNull(args[0]) || IsNull(args[1]))
        {
            return null;
        }

        var text = ToText(args[0]!);
        var length = ToLong(args[1]!);
        return length <= 0 ? string.Empty : length >= text.Length ? text : text[..(int)length];
    }

    private static string? Right(object?[] args)
    {
        CheckCount("RIGHT", args, 2, 2);
        if (IsNull(args[0]) || IsNull(args[1]))
        {
            return null;
        }

        var text = ToText(args[0]!);
        var length = ToLong(args[1]!);
        return length <= 0 ? string.Empty : length >= text.Length ? text : text[^(int)length..];
    }

    private static string? Case(string name, object?[] args, bool upper)
    {
        CheckCount(name, args, 1, 1);
        if (IsNull(args[0]))
        {
            return null;
        }

        var text = ToText(args[0]!);
        return upper ? text.ToUpperInvariant() : text.ToLowerInvariant();
    }

    private static object? If(object?[] args)
    {
        CheckCount("IF", args, 3, 3);
        return IsTrue(args[0]) ? args[1] : args[2];
    }

    /// <summary>MySQL TRUNCATE(x, d): cuts after d decimals without rounding; a negative d cuts left of the point.</summary>
    private static object? Truncate(object?[] args)
    {
        CheckCount("TRUNCATE", args, 2, 2);
        if (IsNull(args[0]) || IsNull(args[1]))
        {
            return null;
        }

        var digits = (int)Math.Clamp(ToLong(args[1]!), -30, 30);
        if (args[0] is long whole)
        {
            if (digits >= 0)
            {
                return whole;
            }
            var step = (long)Math.Pow(10, -digits);
            return whole / step * step;
        }

        var value = ToDouble(args[0]!);
        try
        {
            var factor = (decimal)Math.Pow(10, Math.Abs(digits));
            var number = (decimal)value;
            var cut = digits >= 0 ? decimal.Truncate(number * factor) / factor : decimal.Truncate(number / factor) * factor;
            return (double)cut;
        }
        catch (OverflowException)
        {
            return value;
        }
    }

    private static string? Now(object?[] args, TimeProvider timeProvider, string format, string name)
    {
        CheckCount(name, args, 0, 0);
        return timeProvider.GetLocalNow().ToString(format, CultureInfo.InvariantCulture);
    }

    private static long? DatePart(string name, object?[] args, Func<DateTime, int> part)
    {
        CheckCount(name, args, 1, 1);
        return TryParseDate(args[0], out var date) ? part(date) : null;
    }

    private static long? DateDiff(object?[] args)
    {
        CheckCount("DATEDIFF", args, 2, 2);
        return TryParseDate(args[0], out var first) && TryParseDate(args[1], out var second)
            ? (long)(first.Date - second.Date).TotalDays
            : null;
    }

    private static string? DateFormat(object?[] args)
    {
        CheckCount("DATE_FORMAT", args, 2, 2);
        if (IsNull(args[1]))
        {
            return null;
        }

        var format = ToText(args[1]!);
        var result = new StringBuilder();
        var valid = TryParseDate(args[0], out var date);

        for (var i = 0; i < format.Length; i++)
        {
            if (format[i] != '%' || i == format.Length - 1)
            {
                result.Append(format[i]);
                continue;
            }

            var specifier = format[++i];
            if (specifier == '%')
            {
                result.Append('%');
                continue;
            }

            var pattern = specifier switch
            {
                'Y' => "yyyy",
                'y' => "yy",
                'm' => "MM",
                'c' => "%M",
                'd' => "dd",
                'e' => "%d",
                'H' => "HH",
                'i' => "mm",
                's' => "ss",
                _ => throw new InvalidOperationException(
                    $"DATE_FORMAT: Der Platzhalter %{specifier} wird nicht unterstützt (möglich: %Y %y %m %c %d %e %H %i %s)."),
            };
            if (valid)
            {
                result.Append(date.ToString(pattern, CultureInfo.InvariantCulture));
            }
        }

        return valid ? result.ToString() : null;
    }

    private static bool TryParseDate(object? value, out DateTime date)
    {
        date = default;
        return !IsNull(value)
            && value is string text
            && DateTime.TryParseExact(text.Trim(), _dateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
    }

    /// <summary>MySQL truth: NULL is false, a number is true if it isn't 0, a text counts as the number it starts with (else 0).</summary>
    private static bool IsTrue(object? value) => value switch
    {
        null or DBNull => false,
        long number => number != 0,
        double number => number != 0,
        string text => LeadingNumber(text) != 0,
        _ => true,
    };

    private static double LeadingNumber(string text)
    {
        var span = text.AsSpan().TrimStart();
        var end = 0;
        while (end < span.Length && (char.IsAsciiDigit(span[end]) || span[end] is '.' or '-' or '+' or 'e' or 'E'))
        {
            end++;
        }

        while (end > 0)
        {
            if (double.TryParse(span[..end], NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
            {
                return number;
            }
            end--;
        }
        return 0;
    }

    private static bool IsNull(object? value) => value is null or DBNull;

    private static string ToText(object value) => value switch
    {
        string text => text,
        long number => number.ToString(CultureInfo.InvariantCulture),
        double number => FormatDouble(number),
        byte[] bytes => Encoding.UTF8.GetString(bytes),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty,
    };

    // Like SQLite shows a REAL: "2.0", "1.5".
    private static string FormatDouble(double number)
    {
        var text = number.ToString("R", CultureInfo.InvariantCulture);
        return double.IsFinite(number) && !text.Contains('.', StringComparison.Ordinal) && !text.Contains('E', StringComparison.Ordinal)
            ? text + ".0"
            : text;
    }

    private static long ToLong(object value) => value switch
    {
        long number => number,
        double number => (long)Math.Round(number, MidpointRounding.AwayFromZero),
        _ => (long)Math.Round(LeadingNumber(ToText(value)), MidpointRounding.AwayFromZero),
    };

    private static double ToDouble(object value) => value switch
    {
        long number => number,
        double number => number,
        _ => LeadingNumber(ToText(value)),
    };

    private static void CheckCount(string name, object?[] args, int min, int max)
    {
        if (args.Length < min || args.Length > max)
        {
            throw new InvalidOperationException($"Falsche Anzahl von Argumenten für {name}().");
        }
    }
}
