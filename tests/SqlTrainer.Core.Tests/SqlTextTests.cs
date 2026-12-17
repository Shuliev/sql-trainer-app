namespace SqlTrainer.Core.Tests;

public class SqlTextTests
{
    [Theory]
    [InlineData("SELECT * FROM kunde ORDER BY name", true)]
    [InlineData("select * from kunde order by name", true)]
    [InlineData("SELECT * FROM kunde ORDER   BY name", true)]
    [InlineData("SELECT * FROM kunde\nORDER\nBY name", true)]
    [InlineData("SELECT * FROM (SELECT * FROM kunde ORDER BY id) LIMIT 1", true)]
    [InlineData("SELECT * FROM kunde", false)]
    [InlineData("SELECT * FROM border_by", false)]
    [InlineData("SELECT reorder FROM kunde", false)]
    [InlineData("SELECT * FROM kunde GROUP BY ort", false)]
    public void ContainsOrderByFindsTheKeyword(string sql, bool expected)
    {
        Assert.Equal(expected, SqlText.ContainsOrderBy(sql));
    }

    [Fact]
    public void ContainsOrderByRejectsNull()
    {
        Assert.Throws<ArgumentNullException>(() => SqlText.ContainsOrderBy(null!));
    }

    [Theory]
    [InlineData("SELECT preis / 2 FROM t", true)]
    [InlineData("SELECT 5/2", true)]
    [InlineData("SELECT a FROM t WHERE x = 1 -- 5/2", false)]
    [InlineData("SELECT a /* 5/2 */ FROM t", false)]
    [InlineData("SELECT '5/2' FROM t", false)]
    [InlineData("SELECT \"a/b\" FROM t", false)]
    [InlineData("SELECT a FROM t", false)]
    [InlineData("SELECT '5/2', preis / 2 FROM t", true)]
    public void ContainsDivisionIgnoresCommentsAndStrings(string sql, bool expected) =>
        Assert.Equal(expected, SqlText.ContainsDivision(sql));

    [Fact]
    public void ContainsDivisionRejectsNull() =>
        Assert.Throws<ArgumentNullException>(() => SqlText.ContainsDivision(null!));
}
