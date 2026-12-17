using SqlTrainer.Core.Models;

namespace SqlTrainer.Execution.Tests;

public class ResultSetComparerTests
{
    private readonly ResultSetComparer _comparer = new();

    [Fact]
    public void EqualResultsAreCorrect()
    {
        var result = _comparer.Compare(Rs(["id", "name"], [1L, "Anna"], [2L, "Ben"]), Rs(["id", "name"], [1L, "Anna"], [2L, "Ben"]), orderMatters: true);

        Assert.True(result.IsCorrect);
        Assert.Null(result.Reason);
    }

    [Fact]
    public void ColumnNamesAndAliasesAreIgnored()
    {
        var result = _comparer.Compare(Rs(["id", "name"], [1L, "Anna"]), Rs(["nummer", "kunde"], [1L, "Anna"]), orderMatters: false);

        Assert.True(result.IsCorrect);
    }

    [Fact]
    public void DifferentColumnCountIsWrong()
    {
        var result = _comparer.Compare(Rs(["a", "b"], [1L, 2L]), Rs(["a"], [1L]), orderMatters: false);

        Assert.False(result.IsCorrect);
        Assert.Equal("Die Anzahl der Spalten stimmt nicht.", result.Reason);
    }

    [Fact]
    public void DifferentRowCountIsWrong()
    {
        var result = _comparer.Compare(Rs(["a"], [1L], [2L]), Rs(["a"], [1L]), orderMatters: false);

        Assert.False(result.IsCorrect);
        Assert.Equal("Die Anzahl der Zeilen stimmt nicht.", result.Reason);
    }

    [Fact]
    public void TwoEmptyResultsWithTheSameColumnCountAreCorrect()
    {
        var result = _comparer.Compare(Rs(["a", "b"]), Rs(["x", "y"]), orderMatters: false);

        Assert.True(result.IsCorrect);
    }

    [Fact]
    public void TwoEmptyResultsWithDifferentColumnCountAreWrong()
    {
        var result = _comparer.Compare(Rs(["a", "b"]), Rs(["a"]), orderMatters: false);

        Assert.False(result.IsCorrect);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ColumnsInAnotherOrderAreCorrect(bool orderMatters)
    {
        var expected = Rs(["id", "name", "ort"], [1L, "Anna", "Köln"], [2L, "Ben", "Bonn"]);
        var actual = Rs(["ort", "id", "name"], ["Köln", 1L, "Anna"], ["Bonn", 2L, "Ben"]);

        Assert.True(_comparer.Compare(expected, actual, orderMatters).IsCorrect);
    }

    [Fact]
    public void ManyColumnsInAnotherOrderAreCorrect()
    {
        var expected = Rs(["a", "b", "c", "d", "e"], [1L, "x", 2.5, null, 7L], [2L, "y", 3.5, null, 8L]);
        var actual = Rs(["e", "d", "c", "b", "a"], [7L, null, 2.5, "x", 1L], [8L, null, 3.5, "y", 2L]);

        Assert.True(_comparer.Compare(expected, actual, orderMatters: false).IsCorrect);
    }

    [Fact]
    public void ColumnsThatOnlyMatchAsSetsButNotAsRowsAreWrong()
    {
        // Both columns hold {1, 2} on each side, but the rows pair them differently.
        var expected = Rs(["a", "b"], [1L, 1L], [2L, 2L]);
        var actual = Rs(["a", "b"], [1L, 2L], [2L, 1L]);

        Assert.False(_comparer.Compare(expected, actual, orderMatters: false).IsCorrect);
    }

    [Fact]
    public void IdenticalColumnsAreNotAProblem()
    {
        var expected = Rs(["a", "b", "c"], [1L, 1L, 1L], [2L, 2L, 2L]);
        var actual = Rs(["x", "y", "z"], [1L, 1L, 1L], [2L, 2L, 2L]);

        Assert.True(_comparer.Compare(expected, actual, orderMatters: false).IsCorrect);
    }

    [Fact]
    public void RowOrderIsIgnoredIfItDoesNotMatter()
    {
        var result = _comparer.Compare(Rs(["a"], [1L], [2L], [3L]), Rs(["a"], [3L], [1L], [2L]), orderMatters: false);

        Assert.True(result.IsCorrect);
    }

    [Fact]
    public void RowOrderMustMatchIfItMatters()
    {
        var result = _comparer.Compare(Rs(["a"], [1L], [2L], [3L]), Rs(["a"], [3L], [1L], [2L]), orderMatters: true);

        Assert.False(result.IsCorrect);
        Assert.Equal("Die Reihenfolge der Zeilen stimmt nicht.", result.Reason);
    }

    [Fact]
    public void WrongValuesWithOrderAreNotReportedAsOrderProblem()
    {
        var result = _comparer.Compare(Rs(["a"], [1L], [2L]), Rs(["a"], [1L], [9L]), orderMatters: true);

        Assert.False(result.IsCorrect);
        Assert.Equal("Das Ergebnis weicht von der erwarteten Lösung ab.", result.Reason);
    }

    [Fact]
    public void DuplicatesCount()
    {
        // The same set of rows, but a different number of copies.
        var result = _comparer.Compare(Rs(["a"], [1L], [1L], [2L]), Rs(["a"], [1L], [2L], [2L]), orderMatters: false);

        Assert.False(result.IsCorrect);
    }

    [Fact]
    public void NullEqualsNullButNothingElse()
    {
        Assert.True(_comparer.Compare(Rs(["a"], [new object?[] { null }]), Rs(["a"], [new object?[] { null }]), orderMatters: false).IsCorrect);
        Assert.False(_comparer.Compare(Rs(["a"], [new object?[] { null }]), Rs(["a"], [""]), orderMatters: false).IsCorrect);
        Assert.False(_comparer.Compare(Rs(["a"], [new object?[] { null }]), Rs(["a"], [0L]), orderMatters: false).IsCorrect);
    }

    [Fact]
    public void IntegerAndRealWithTheSameValueAreEqual()
    {
        Assert.True(_comparer.Compare(Rs(["a"], [2L]), Rs(["a"], [2.0]), orderMatters: false).IsCorrect);
        Assert.True(_comparer.Compare(Rs(["a"], [0L]), Rs(["a"], [-0.0]), orderMatters: false).IsCorrect);
        Assert.False(_comparer.Compare(Rs(["a"], [2L]), Rs(["a"], [2.5]), orderMatters: false).IsCorrect);
    }

    [Fact]
    public void MixedIntegerAndRealColumnsInOneRowAreEqual()
    {
        // The original sorts such rows by a key that depends on the type; here the type must not matter.
        var result = _comparer.Compare(Rs(["a", "b"], [1L, 1.0]), Rs(["a", "b"], [1.0, 1L]), orderMatters: false);

        Assert.True(result.IsCorrect);
    }

    [Fact]
    public void FloatingPointHasNoTolerance()
    {
        var result = _comparer.Compare(Rs(["a"], [0.3]), Rs(["a"], [0.1 + 0.2]), orderMatters: false);

        Assert.False(result.IsCorrect);
    }

    [Fact]
    public void TextIsCaseSensitiveAndNotTrimmed()
    {
        Assert.False(_comparer.Compare(Rs(["a"], ["Anna"]), Rs(["a"], ["anna"]), orderMatters: false).IsCorrect);
        Assert.False(_comparer.Compare(Rs(["a"], ["Anna"]), Rs(["a"], ["Anna "]), orderMatters: false).IsCorrect);
    }

    [Fact]
    public void TextAndNumberWithTheSameDigitsAreDifferent()
    {
        Assert.False(_comparer.Compare(Rs(["a"], [1L]), Rs(["a"], ["1"]), orderMatters: false).IsCorrect);
    }

    [Fact]
    public void ValuesThatLookLikeSeparatorsDoNotCollide()
    {
        // ("ab", "c") and ("a", "bc") would be the same text if values were glued together without a length.
        var result = _comparer.Compare(Rs(["a", "b"], ["ab", "c"]), Rs(["a", "b"], ["a", "bc"]), orderMatters: false);

        Assert.False(result.IsCorrect);
    }

    [Fact]
    public void BlobsAreComparedByContent()
    {
        Assert.True(_comparer.Compare(Rs(["a"], [new byte[] { 1, 2 }]), Rs(["a"], [new byte[] { 1, 2 }]), orderMatters: false).IsCorrect);
        Assert.False(_comparer.Compare(Rs(["a"], [new byte[] { 1, 2 }]), Rs(["a"], [new byte[] { 1, 3 }]), orderMatters: false).IsCorrect);
    }

    [Fact]
    public void ResultsCutOffOnBothSidesCannotBeCompared()
    {
        var expected = new ResultSet(["a"], [[1L]], isTruncated: true);
        var actual = new ResultSet(["a"], [[1L]], isTruncated: true);

        var result = _comparer.Compare(expected, actual, orderMatters: false);

        Assert.False(result.IsCorrect);
        Assert.Equal("Das Ergebnis ist zu groß für den Vergleich.", result.Reason);
    }

    [Fact]
    public void ResultCutOffOnOneSideIsWrong()
    {
        var expected = new ResultSet(["a"], [[1L]]);
        var actual = new ResultSet(["a"], [[1L]], isTruncated: true);

        Assert.False(_comparer.Compare(expected, actual, orderMatters: false).IsCorrect);
    }

    [Fact]
    public void NullArgumentsAreRejected()
    {
        Assert.Throws<ArgumentNullException>(() => _comparer.Compare(null!, Rs(["a"]), orderMatters: false));
        Assert.Throws<ArgumentNullException>(() => _comparer.Compare(Rs(["a"]), null!, orderMatters: false));
    }

    private static ResultSet Rs(string[] columns, params object?[][] rows) => new(columns, rows);
}
