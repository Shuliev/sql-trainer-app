namespace SqlTrainer.Core.Tests;

public class NoCaseCollationTests
{
    [Theory]
    [InlineData("a TEXT", "a TEXT COLLATE NOCASE")]
    [InlineData("a VARCHAR(100)", "a VARCHAR(100) COLLATE NOCASE")]
    [InlineData("a VARCHAR ( 20 ) NOT NULL", "a VARCHAR ( 20 ) COLLATE NOCASE NOT NULL")]
    [InlineData("a CHAR(2) DEFAULT 'x,y'", "a CHAR(2) COLLATE NOCASE DEFAULT 'x,y'")]
    [InlineData("a nvarchar(5)", "a nvarchar(5) COLLATE NOCASE")]
    [InlineData("a LONGTEXT", "a LONGTEXT COLLATE NOCASE")]
    [InlineData("\"my col\" TEXT", "\"my col\" TEXT COLLATE NOCASE")]
    [InlineData("`a` TEXT NOT NULL", "`a` TEXT COLLATE NOCASE NOT NULL")]
    public void TextColumnsGetNoCase(string column, string expected)
    {
        var result = DatabaseScriptNormalizer.Normalize($"CREATE TABLE t (id INTEGER, {column}, z INTEGER);");

        Assert.EndsWith($"CREATE TABLE t (id INTEGER, {expected}, z INTEGER);", result, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("a TEXT COLLATE BINARY")]
    [InlineData("a TEXT NOT NULL COLLATE RTRIM")]
    [InlineData("a VARCHAR(5) COLLATE NOCASE")]
    public void ExistingCollationIsKept(string column)
    {
        var result = DatabaseScriptNormalizer.Normalize($"CREATE TABLE t (id INTEGER, {column});");

        Assert.EndsWith($"CREATE TABLE t (id INTEGER, {column});", result, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("n INTEGER")]
    [InlineData("n DECIMAL(10,2)")]
    [InlineData("n REAL")]
    [InlineData("n DATE")]
    [InlineData("n INTEGER PRIMARY KEY")]
    [InlineData("PRIMARY KEY (id)")]
    [InlineData("UNIQUE (id)")]
    [InlineData("FOREIGN KEY (id) REFERENCES other (id)")]
    [InlineData("CHECK (id > 0)")]
    public void OtherColumnsAndConstraintsStayUntouched(string definition)
    {
        var script = $"CREATE TABLE t (id INTEGER, {definition});";

        Assert.EndsWith(script, DatabaseScriptNormalizer.Normalize(script), StringComparison.Ordinal);
    }

    [Fact]
    public void AllTablesAreHandledAndTextInStringsOrCommentsIsIgnored()
    {
        const string script = "CREATE TABLE a (x TEXT, y INTEGER); -- b (z TEXT)\nINSERT INTO a VALUES ('(q TEXT, r)', 1);\nCREATE TABLE b (z VARCHAR(3));";

        var result = DatabaseScriptNormalizer.Normalize(script);

        Assert.Contains("CREATE TABLE a (x TEXT COLLATE NOCASE, y INTEGER);", result, StringComparison.Ordinal);
        Assert.Contains("-- b (z TEXT)\n", result, StringComparison.Ordinal);
        Assert.Contains("'(q TEXT, r)'", result, StringComparison.Ordinal);
        Assert.Contains("CREATE TABLE b (z VARCHAR(3) COLLATE NOCASE);", result, StringComparison.Ordinal);
    }

    [Fact]
    public void MySqlScriptGetsNoCaseAfterConversion()
    {
        const string script = "CREATE TABLE t (id INT AUTO_INCREMENT PRIMARY KEY, name VARCHAR(50) NOT NULL) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;";

        var result = DatabaseScriptNormalizer.Normalize(script);

        Assert.EndsWith("CREATE TABLE t (id INTEGER PRIMARY KEY AUTOINCREMENT, name VARCHAR(50) COLLATE NOCASE NOT NULL);", result, StringComparison.Ordinal);
    }

    [Fact]
    public void NormalizeTwiceGivesTheSameResult()
    {
        const string script = "CREATE TABLE t (id INT AUTO_INCREMENT PRIMARY KEY, a TEXT, b VARCHAR(5) COLLATE BINARY, c CHAR(1));\nINSERT INTO t (a) VALUES (\"x\");";

        var once = DatabaseScriptNormalizer.Normalize(script);

        Assert.Equal(once, DatabaseScriptNormalizer.Normalize(once));
    }
}
