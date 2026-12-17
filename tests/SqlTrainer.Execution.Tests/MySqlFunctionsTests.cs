namespace SqlTrainer.Execution.Tests;

public sealed class MySqlFunctionsTests : IDisposable
{
    private readonly TestDatabaseFolder _folder = new();
    private readonly SqliteQueryExecutor _executor;

    public MySqlFunctionsTests()
    {
        _folder.CreateDatabase("Db", "CREATE TABLE t (id INTEGER, name TEXT, d TEXT); INSERT INTO t VALUES (1, 'Anna', '2024-03-05 14:07:09'), (2, NULL, NULL);");
        // 2026-12-24 18:30:05 local time.
        _executor = new SqliteQueryExecutor(_folder, new FixedTimeProvider(new DateTimeOffset(2026, 12, 24, 18, 30, 5, TimeSpan.Zero)));
    }

    public void Dispose() => _folder.Dispose();

    [Theory]
    [InlineData("SELECT CONCAT('a', 'b', 'c')", "abc")]
    [InlineData("SELECT CONCAT('a', 1, 2.5)", "a12.5")]
    [InlineData("SELECT CONCAT('a', NULL)", null)]
    [InlineData("SELECT CONCAT(name, '!') FROM t WHERE id = 2", null)]
    [InlineData("SELECT CONCAT_WS('-', 'a', NULL, 'c')", "a-c")]
    [InlineData("SELECT CONCAT_WS(NULL, 'a', 'b')", null)]
    [InlineData("SELECT CONCAT_WS(', ', name, id) FROM t WHERE id = 1", "Anna, 1")]
    public async Task ConcatFollowsMySqlNullRules(string sql, string? expected) =>
        Assert.Equal(expected, await Scalar(sql));

    [Theory]
    [InlineData("SELECT IF(1 > 0, 'ja', 'nein')", "ja")]
    [InlineData("SELECT IF(1 < 0, 'ja', 'nein')", "nein")]
    [InlineData("SELECT IF(NULL, 'ja', 'nein')", "nein")]
    [InlineData("SELECT IF('abc', 'ja', 'nein')", "nein")]
    [InlineData("SELECT IF('2x', 'ja', 'nein')", "ja")]
    [InlineData("SELECT IF(0.0, 'ja', 'nein')", "nein")]
    public async Task IfUsesMySqlTruth(string sql, string expected) =>
        Assert.Equal(expected, await Scalar(sql));

    [Fact]
    public async Task IfKeepsTheTypeOfTheChosenBranch()
    {
        Assert.Equal(5L, await Scalar("SELECT IF(1, 5, 'x')"));
        Assert.Null(await Scalar("SELECT IF(0, 5, NULL)"));
    }

    [Theory]
    [InlineData("SELECT NOW()", "2026-12-24 18:30:05")]
    [InlineData("SELECT CURDATE()", "2026-12-24")]
    [InlineData("SELECT CURTIME()", "18:30:05")]
    public async Task ClockFunctionsUseTheTimeProvider(string sql, string expected) =>
        Assert.Equal(expected, await Scalar(sql));

    [Theory]
    [InlineData("SELECT YEAR('2024-03-05 14:07:09')", 2024L)]
    [InlineData("SELECT MONTH('2024-03-05')", 3L)]
    [InlineData("SELECT DAY('2024-03-05')", 5L)]
    [InlineData("SELECT DAYOFMONTH('2024-03-05 14:07:09')", 5L)]
    [InlineData("SELECT HOUR('2024-03-05 14:07:09')", 14L)]
    [InlineData("SELECT MINUTE('2024-03-05 14:07:09')", 7L)]
    [InlineData("SELECT YEAR('2024-3-5')", 2024L)]
    [InlineData("SELECT YEAR(d) FROM t WHERE id = 1", 2024L)]
    public async Task DatePartsAreRead(string sql, long expected) =>
        Assert.Equal(expected, await Scalar(sql));

    [Theory]
    [InlineData("SELECT YEAR(NULL)")]
    [InlineData("SELECT YEAR('kein Datum')")]
    [InlineData("SELECT MONTH(d) FROM t WHERE id = 2")]
    [InlineData("SELECT DATEDIFF('2024-03-05', NULL)")]
    [InlineData("SELECT DATEDIFF('2024-03-05', 'x')")]
    [InlineData("SELECT DATE_FORMAT(NULL, '%Y')")]
    [InlineData("SELECT DATE_FORMAT('x', '%Y')")]
    public async Task InvalidOrNullDatesGiveNull(string sql) =>
        Assert.Null(await Scalar(sql));

    [Theory]
    [InlineData("SELECT DATEDIFF('2024-03-05', '2024-03-01')", 4L)]
    [InlineData("SELECT DATEDIFF('2024-03-01', '2024-03-05')", -4L)]
    [InlineData("SELECT DATEDIFF('2024-03-05 23:59:59', '2024-03-05 00:00:00')", 0L)]
    [InlineData("SELECT DATEDIFF('2025-01-01', '2024-01-01')", 366L)]
    public async Task DateDiffCountsDays(string sql, long expected) =>
        Assert.Equal(expected, await Scalar(sql));

    [Theory]
    [InlineData("SELECT DATE_FORMAT('2024-03-05 14:07:09', '%Y-%m-%d %H:%i:%s')", "2024-03-05 14:07:09")]
    [InlineData("SELECT DATE_FORMAT('2024-03-05 04:07:09', '%d.%c.%y %e %H')", "05.3.24 5 04")]
    [InlineData("SELECT DATE_FORMAT('2024-03-05', '100%%')", "100%")]
    public async Task DateFormatSupportsTheListedSpecifiers(string sql, string expected) =>
        Assert.Equal(expected, await Scalar(sql));

    [Fact]
    public async Task DateFormatUnknownSpecifierIsAClearError()
    {
        var result = await _executor.ExecuteAsync("Db", "SELECT DATE_FORMAT('2024-03-05', '%M')");

        Assert.False(result.IsSuccess);
        Assert.Contains("%M", result.ErrorMessage, StringComparison.Ordinal);
        Assert.Contains("DATE_FORMAT", result.ErrorMessage, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("SELECT LEFT('Hallo', 2)", "Ha")]
    [InlineData("SELECT LEFT('Hallo', 99)", "Hallo")]
    [InlineData("SELECT LEFT('Hallo', 0)", "")]
    [InlineData("SELECT LEFT('Hallo', -1)", "")]
    [InlineData("SELECT RIGHT('Hallo', 3)", "llo")]
    [InlineData("SELECT RIGHT('Hallo', 99)", "Hallo")]
    [InlineData("SELECT RIGHT('Hallo', 0)", "")]
    [InlineData("SELECT LEFT(12345, 2)", "12")]
    [InlineData("SELECT LEFT(NULL, 2)", null)]
    [InlineData("SELECT RIGHT('abc', NULL)", null)]
    [InlineData("SELECT LCASE('ÄBC')", "äbc")]
    [InlineData("SELECT UCASE('äbc')", "ÄBC")]
    [InlineData("SELECT UCASE(NULL)", null)]
    public async Task TextFunctions(string sql, string? expected) =>
        Assert.Equal(expected, await Scalar(sql));

    [Theory]
    [InlineData("SELECT TRUNCATE(1.999, 1)", 1.9)]
    [InlineData("SELECT TRUNCATE(-1.999, 2)", -1.99)]
    [InlineData("SELECT TRUNCATE(122.5, -1)", 120.0)]
    [InlineData("SELECT TRUNCATE(1.5, 0)", 1.0)]
    public async Task TruncateCutsWithoutRounding(string sql, double expected) =>
        Assert.Equal(expected, Convert.ToDouble(await Scalar(sql), System.Globalization.CultureInfo.InvariantCulture));

    [Fact]
    public async Task TruncateKeepsIntegersAndNull()
    {
        Assert.Equal(7L, await Scalar("SELECT TRUNCATE(7, 2)"));
        Assert.Equal(120L, await Scalar("SELECT TRUNCATE(123, -1)"));
        Assert.Null(await Scalar("SELECT TRUNCATE(NULL, 1)"));
        Assert.Null(await Scalar("SELECT TRUNCATE(1.5, NULL)"));
    }

    [Fact]
    public async Task WrongArgumentCountIsAnError()
    {
        var result = await _executor.ExecuteAsync("Db", "SELECT LEFT('abc')");

        Assert.False(result.IsSuccess);
    }

    // SQLite versions differ in which math functions they ship; these must exist because MySQL has them.
    [Theory]
    [InlineData("SELECT FLOOR(2.7)", 2.0)]
    [InlineData("SELECT CEIL(2.1)", 3.0)]
    [InlineData("SELECT CEILING(2.1)", 3.0)]
    [InlineData("SELECT POW(2, 10)", 1024.0)]
    [InlineData("SELECT POWER(2, 3)", 8.0)]
    [InlineData("SELECT SQRT(16)", 4.0)]
    public async Task MathFunctionsExist(string sql, double expected) =>
        Assert.Equal(expected, Convert.ToDouble(await Scalar(sql), System.Globalization.CultureInfo.InvariantCulture));

    [Fact]
    public async Task FunctionsWorkOnTableColumns()
    {
        var result = await _executor.ExecuteAsync("Db", "SELECT CONCAT(UCASE(LEFT(name, 1)), LCASE(SUBSTR(name, 2))) FROM t ORDER BY id");

        Assert.True(result.IsSuccess);
        Assert.Equal("Anna", result.ResultSet!.Rows[0][0]);
        Assert.Null(result.ResultSet.Rows[1][0]);
    }

    private async Task<object?> Scalar(string sql)
    {
        var result = await _executor.ExecuteAsync("Db", sql);

        Assert.True(result.IsSuccess, result.ErrorMessage);
        return result.ResultSet!.Rows[0][0];
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }
}
