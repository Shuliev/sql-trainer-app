using System.Text;

namespace SqlTrainer.Core.Tests;

public class Utf8TextTests
{
    [Fact]
    public void DecodeReturnsText() =>
        Assert.Equal("Größe", Utf8Text.Decode(Encoding.UTF8.GetBytes("Größe"), "aufgaben.txt"));

    [Fact]
    public void DecodeDropsByteOrderMark() =>
        Assert.Equal("abc", Utf8Text.Decode([0xEF, 0xBB, 0xBF, .. "abc"u8], "aufgaben.txt"));

    [Fact]
    public void DecodeRejectsInvalidUtf8WithFileNameInMessage()
    {
        // 0xE4 is "ä" in Windows-1252 but not valid UTF-8 here.
        var exception = Assert.Throws<InvalidDatabasePackageException>(() => Utf8Text.Decode([0x4B, 0xE4, 0x73, 0x65], "aufgaben.txt"));

        Assert.Equal("Die Datei \"aufgaben.txt\" ist nicht UTF-8-kodiert.", exception.Message);
    }
}
