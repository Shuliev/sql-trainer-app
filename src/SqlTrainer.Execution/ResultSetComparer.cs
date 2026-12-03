using System.Globalization;
using SqlTrainer.Core.Abstractions;
using SqlTrainer.Core.Models;

namespace SqlTrainer.Execution;

/// <summary>
/// Compares two result sets the way the Spider test-suite evaluation does (Zhong et al., EMNLP 2020,
/// <c>exec_eval.py</c>, function <c>result_eq</c>):
/// <list type="bullet">
/// <item>Column names and aliases are ignored; the learner's columns may come in a different order
/// (some permutation of them has to match the expected columns).</item>
/// <item>If <c>orderMatters</c> is false, rows are compared as a multiset (duplicates count, order doesn't);
/// otherwise the rows must match in the same order.</item>
/// <item>NULL equals NULL; numbers compare by value (<c>1</c> equals <c>1.0</c>); text is case-sensitive;
/// no tolerance for floating point.</item>
/// </list>
/// Differences to the original, on purpose: the column count is compared from <see cref="ResultSet.Columns"/>
/// (so two empty results with a different number of columns differ); and instead of trying every column
/// permutation, only columns whose values match as a whole are paired. That gives the same verdict, but fast.
/// </summary>
public sealed class ResultSetComparer : IResultComparer
{
    // Upper bound for the column permutations that are checked row by row (7! = 5040 stays below it).
    private const int _maxPermutations = 10_000;

    public CheckResult Compare(ResultSet expected, ResultSet actual, bool orderMatters)
    {
        ArgumentNullException.ThrowIfNull(expected);
        ArgumentNullException.ThrowIfNull(actual);

        if (expected.Columns.Count != actual.Columns.Count)
        {
            return Wrong("Die Anzahl der Spalten stimmt nicht.");
        }

        // A cut-off result can't be compared reliably. If only one side was cut off, the row counts differ anyway.
        if (expected.IsTruncated && actual.IsTruncated)
        {
            return Wrong("Das Ergebnis ist zu groß für den Vergleich.");
        }

        if (expected.IsTruncated || actual.IsTruncated || expected.Rows.Count != actual.Rows.Count)
        {
            return Wrong("Die Anzahl der Zeilen stimmt nicht.");
        }

        var expectedCells = ToCellKeys(expected);
        var actualCells = ToCellKeys(actual);

        if (Matches(expectedCells, actualCells, expected.Columns.Count, ordered: orderMatters))
        {
            return new CheckResult(true);
        }

        // Only the order is wrong: tell the learner, that is something they can fix.
        if (orderMatters && Matches(expectedCells, actualCells, expected.Columns.Count, ordered: false))
        {
            return Wrong("Die Reihenfolge der Zeilen stimmt nicht.");
        }

        return Wrong("Das Ergebnis weicht von der erwarteten Lösung ab.");
    }

    private static CheckResult Wrong(string reason) => new(false, reason);

    /// <summary>True if some permutation of the learner's columns turns the actual rows into the expected rows.</summary>
    private static bool Matches(string[][] expected, string[][] actual, int columnCount, bool ordered)
    {
        var expectedRows = expected.Select(row => string.Concat(row)).ToArray();
        var expectedBag = ordered ? null : CountRows(expectedRows);

        // A column can only be paired with one that holds the same values (same sequence, or same multiset if order is free).
        var expectedColumns = ColumnSignatures(expected, columnCount, ordered);
        var actualColumns = ColumnSignatures(actual, columnCount, ordered);

        return new PermutationSearch(actual, expectedRows, expectedBag, expectedColumns, actualColumns).Assign(0);
    }

    /// <summary>
    /// Depth-first search for the column permutation: <see cref="Assign"/> pairs expected column <c>column</c>
    /// with every unused learner column of equal signature, then continues with the next expected column.
    /// At the end (all columns paired) the rows are compared.
    /// </summary>
    private sealed class PermutationSearch(
        string[][] actual,
        string[] expectedRows,
        Dictionary<string, int>? expectedBag,
        string[] expectedColumns,
        string[] actualColumns)
    {
        // permutation[i] = learner column that is paired with expected column i.
        private readonly int[] _permutation = new int[expectedColumns.Length];
        private readonly bool[] _used = new bool[expectedColumns.Length];
        private int _checkedPermutations;

        /// <returns>True if columns <paramref name="column"/> and following can be paired so that the rows match.</returns>
        public bool Assign(int column)
        {
            if (column == expectedColumns.Length)
            {
                _checkedPermutations++;
                return RowsMatch(actual, _permutation, expectedRows, expectedBag);
            }

            for (var candidate = 0; candidate < actualColumns.Length; candidate++)
            {
                if (_used[candidate] || actualColumns[candidate] != expectedColumns[column])
                {
                    continue;
                }

                if (_checkedPermutations >= _maxPermutations)
                {
                    return false;
                }

                _used[candidate] = true;
                _permutation[column] = candidate;
                if (Assign(column + 1))
                {
                    return true;
                }

                _used[candidate] = false;
            }

            return false;
        }
    }

    private static bool RowsMatch(string[][] actual, int[] permutation, string[] expectedRows, Dictionary<string, int>? expectedBag)
    {
        var permutedRows = actual.Select(row => string.Concat(permutation.Select(column => row[column]))).ToArray();

        return expectedBag is null
            ? permutedRows.SequenceEqual(expectedRows, StringComparer.Ordinal)
            : CountRows(permutedRows).Count == expectedBag.Count && CountRows(permutedRows).All(pair => expectedBag.TryGetValue(pair.Key, out var count) && count == pair.Value);
    }

    private static Dictionary<string, int> CountRows(string[] rows)
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            counts[row] = counts.GetValueOrDefault(row) + 1;
        }

        return counts;
    }

    private static string[] ColumnSignatures(string[][] rows, int columnCount, bool ordered)
    {
        var signatures = new string[columnCount];
        for (var column = 0; column < columnCount; column++)
        {
            var cells = rows.Select(row => row[column]);
            signatures[column] = string.Concat(ordered ? cells : cells.Order(StringComparer.Ordinal));
        }

        return signatures;
    }

    private static string[][] ToCellKeys(ResultSet resultSet) =>
        resultSet.Rows.Select(row => row.Select(Key).ToArray()).ToArray();

    /// <summary>
    /// Text that is equal for two values exactly if they count as equal, and that can be concatenated
    /// without ambiguity (every key ends with a terminator or carries its length).
    /// </summary>
    private static string Key(object? value) => value switch
    {
        null => "N",
        long number => IntegerKey(number),
        int number => IntegerKey(number),
        short number => IntegerKey(number),
        byte number => IntegerKey(number),
        double number => RealKey(number),
        float number => RealKey(number),
        string text => string.Create(CultureInfo.InvariantCulture, $"T{text.Length}:{text}"),
        byte[] bytes => $"B{Convert.ToHexString(bytes)};",
        _ => string.Create(CultureInfo.InvariantCulture, $"O{value.GetType().FullName}:{value};"),
    };

    private static string IntegerKey(long number) => string.Create(CultureInfo.InvariantCulture, $"I{number};");

    // 1 and 1.0 are the same number, so a whole double becomes an integer key; -0.0 becomes 0.
    private static string RealKey(double number) =>
        Math.Abs(number) < 9.2e18 && number == Math.Floor(number)
            ? IntegerKey((long)number)
            : string.Create(CultureInfo.InvariantCulture, $"R{number:R};");
}
