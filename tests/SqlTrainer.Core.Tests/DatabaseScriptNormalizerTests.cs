namespace SqlTrainer.Core.Tests;

public class DatabaseScriptNormalizerTests
{
    [Fact]
    public void Normalize_ReplacesEverythingBeforeFirstCreateTable()
    {
        const string script = "-- CREATE TABLE in comment\nSET NAMES utf8mb4;\nDROP DATABASE IF EXISTS x;\nUSE x;\n\nCREATE TABLE A (id INT);\nCREATE TABLE `B` (id INT);\n";

        var result = DatabaseScriptNormalizer.Normalize(script);

        Assert.Equal(
            "PRAGMA foreign_keys = ON;\n\nDROP TABLE IF EXISTS A;\nDROP TABLE IF EXISTS `B`;\n\nCREATE TABLE A (id INT);\nCREATE TABLE `B` (id INT);\n",
            result);
    }

    [Fact]
    public void Normalize_IgnoresCreateTableInsideBlockCommentsAndMultilineStrings()
    {
        const string script = "/*\nCREATE TABLE fake (id);\n*/\nSET x = 1;\nCREATE TABLE A (note TEXT DEFAULT 'a\nCREATE TABLE fake2 (id)\nb');\n";

        var result = DatabaseScriptNormalizer.Normalize(script);

        Assert.Equal(
            "PRAGMA foreign_keys = ON;\n\nDROP TABLE IF EXISTS A;\n\nCREATE TABLE A (note TEXT COLLATE NOCASE DEFAULT 'a\nCREATE TABLE fake2 (id)\nb');\n",
            result);
    }

    [Theory]
    [InlineData("CREATE TABLE t (id INT AUTO_INCREMENT PRIMARY KEY);", "CREATE TABLE t (id INTEGER PRIMARY KEY AUTOINCREMENT);")]
    [InlineData("CREATE TABLE t (id INT(11) NOT NULL AUTO_INCREMENT);", "CREATE TABLE t (id INTEGER PRIMARY KEY AUTOINCREMENT);")]
    [InlineData("CREATE TABLE t (id INT AUTO_INCREMENT PRIMARY KEY, n TEXT);", "CREATE TABLE t (id INTEGER PRIMARY KEY AUTOINCREMENT, n TEXT COLLATE NOCASE);")]
    [InlineData("CREATE TABLE t (id INT AUTO_INCREMENT, PRIMARY KEY (id));", "CREATE TABLE t (id INTEGER PRIMARY KEY AUTOINCREMENT);")]
    [InlineData("CREATE TABLE t (id INT AUTO_INCREMENT,\n  n TEXT,\n  PRIMARY KEY (id)\n);", "CREATE TABLE t (id INTEGER PRIMARY KEY AUTOINCREMENT,\n  n TEXT COLLATE NOCASE\n);")]
    public void Normalize_AutoIncrementKeepsClosingParenAndSemicolon(string script, string expected)
    {
        var result = DatabaseScriptNormalizer.Normalize(script);

        Assert.EndsWith("\n\n" + expected, result);
    }

    [Theory]
    [InlineData("CREATE TABLE t (x INTEGER CHECK (x > 0) DEFAULT 1, y TEXT);", "CREATE TABLE t (x INTEGER CHECK (x > 0) DEFAULT 1, y TEXT COLLATE NOCASE);")]
    [InlineData("CREATE TABLE t (x INTEGER CHECK (x > 0) DEFAULT 1, y TEXT) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;", "CREATE TABLE t (x INTEGER CHECK (x > 0) DEFAULT 1, y TEXT COLLATE NOCASE);")]
    public void Normalize_RemovesTableOptionsOnlyAfterTableDefinition(string script, string expected)
    {
        var result = DatabaseScriptNormalizer.Normalize(script);

        Assert.EndsWith("\n\n" + expected, result);
    }

    [Fact]
    public void Normalize_ConvertsInsertIgnoreOnlyInCode()
    {
        const string script = "CREATE TABLE t (a TEXT);\n-- INSERT IGNORE\nINSERT IGNORE INTO t VALUES ('INSERT IGNORE');\n";

        var result = DatabaseScriptNormalizer.Normalize(script);

        Assert.EndsWith("-- INSERT IGNORE\nINSERT OR IGNORE INTO t VALUES ('INSERT IGNORE');\n", result);
    }

    [Fact]
    public void Normalize_KeepsDoubleQuotedColumnReferencesAfterOperators()
    {
        const string script = "CREATE TABLE t (a TEXT, b TEXT);\nUPDATE t SET a = \"b\";\nSELECT * FROM t WHERE a = \"x\";\n";

        var result = DatabaseScriptNormalizer.Normalize(script);

        Assert.EndsWith("UPDATE t SET a = \"b\";\nSELECT * FROM t WHERE a = 'x';\n", result);
    }

    [Fact]
    public void Normalize_IsIdempotent()
    {
        const string script = "PRAGMA foreign_keys = ON;\nDROP TABLE IF EXISTS a;\n\nCREATE TABLE a (id INT);\n";

        var once = DatabaseScriptNormalizer.Normalize(script);

        Assert.Equal(once, DatabaseScriptNormalizer.Normalize(once));
    }

    [Fact]
    public void Normalize_WithoutCreateTable_ReturnsScriptUnchanged() =>
        Assert.Equal("SELECT 1;", DatabaseScriptNormalizer.Normalize("SELECT 1;"));

    [Fact]
    public void Normalize_ConvertsMySqlAutoIncrementKey()
    {
        var result = DatabaseScriptNormalizer.Normalize("CREATE TABLE a (id INT AUTO_INCREMENT PRIMARY KEY, n TEXT);");

        Assert.Contains("id INTEGER PRIMARY KEY AUTOINCREMENT, n TEXT", result, StringComparison.Ordinal);
    }

    [Fact]
    public void Normalize_FoldsSeparatePrimaryKeyIntoAutoIncrementColumn()
    {
        const string script = "CREATE TABLE a (\n  id INT NOT NULL AUTO_INCREMENT,\n  n TEXT,\n  PRIMARY KEY (id),\n  CHECK (n > 0)\n);\nCREATE TABLE b (\n  id INT NOT NULL AUTO_INCREMENT,\n  n TEXT,\n  PRIMARY KEY (id)\n);";

        var result = DatabaseScriptNormalizer.Normalize(script);

        Assert.Contains("CREATE TABLE a (\n  id INTEGER PRIMARY KEY AUTOINCREMENT,\n  n TEXT COLLATE NOCASE,\n  CHECK (n > 0)\n);", result, StringComparison.Ordinal);
        Assert.Contains("CREATE TABLE b (\n  id INTEGER PRIMARY KEY AUTOINCREMENT,\n  n TEXT COLLATE NOCASE\n);", result, StringComparison.Ordinal);
    }

    [Fact]
    public void Normalize_RemovesMySqlTableOptions()
    {
        var result = DatabaseScriptNormalizer.Normalize("CREATE TABLE a (id INT) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;");

        Assert.EndsWith("CREATE TABLE a (id INT);", result, StringComparison.Ordinal);
    }

    [Fact]
    public void Normalize_ConvertsDoubleQuotedStringsOnlyWhereValuesAreExpected()
    {
        const string script = "CREATE TABLE \"t\" (\"a\" TEXT DEFAULT \"x\");\nINSERT INTO t (\"a\") VALUES (\"it's\"), (\"say \"\"hi\"\"\");\nSELECT * FROM t WHERE \"a\" = \"x\" AND \"a\" IN (\"y\", 'z');";

        var result = DatabaseScriptNormalizer.Normalize(script);

        Assert.Contains("CREATE TABLE \"t\" (\"a\" TEXT COLLATE NOCASE DEFAULT 'x');", result, StringComparison.Ordinal);
        Assert.Contains("INSERT INTO t (\"a\") VALUES ('it''s'), ('say \"hi\"');", result, StringComparison.Ordinal);
        Assert.Contains("WHERE \"a\" = 'x' AND \"a\" IN ('y', 'z');", result, StringComparison.Ordinal);
    }

    [Fact]
    public void Normalize_LeavesQuotesInCommentsAndStringsAlone()
    {
        const string script = "CREATE TABLE a (id INT);\n-- VALUES (\"x\")\nINSERT INTO a VALUES (1); /* \"y\" */";

        Assert.EndsWith(script, DatabaseScriptNormalizer.Normalize(script), StringComparison.Ordinal);
    }

    [Fact]
    public void Normalize_ConvertsInsertIgnore() =>
        Assert.Contains("INSERT OR IGNORE INTO a", DatabaseScriptNormalizer.Normalize("CREATE TABLE a (id INT);\nINSERT IGNORE INTO a VALUES (1);"), StringComparison.Ordinal);

    [Theory]
    [InlineData("CREATE TABLE a (id INT);\nDELIMITER //\nSELECT 1//")]
    [InlineData("CREATE TABLE a (id INT);\nCREATE PROCEDURE p() SELECT 1;")]
    [InlineData("CREATE TABLE a (s ENUM('x','y'));")]
    [InlineData("CREATE TABLE a (id INT);\nALTER TABLE a ADD CONSTRAINT c CHECK (id > 0);")]
    public void Normalize_RejectsUnsupportedMySqlFeatures(string script) =>
        Assert.Throws<InvalidDatabasePackageException>(() => DatabaseScriptNormalizer.Normalize(script));

    [Fact]
    public void Normalize_IgnoresUnsupportedKeywordsInCommentsAndStrings()
    {
        const string script = "CREATE TABLE a (t TEXT);\n-- DELIMITER //\nINSERT INTO a VALUES ('ENUM(1)');";

        Assert.Contains("'ENUM(1)'", DatabaseScriptNormalizer.Normalize(script), StringComparison.Ordinal);
    }
}
