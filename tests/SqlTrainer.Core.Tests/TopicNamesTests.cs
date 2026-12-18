using SqlTrainer.Core.Models;

namespace SqlTrainer.Core.Tests;

public class TopicNamesTests
{
    [Theory]
    [InlineData("SELECT", "select")]
    [InlineData(" SELECT-Anweisung ", "select-anweisung")]
    [InlineData("Group  By / Having", "group-by-having")]
    [InlineData("Übersicht über Daten", "übersicht-über-daten")]
    [InlineData("???", "thema")]
    public void GetKey_IsUrlSafeAndIgnoresCaseAndPunctuation(string topic, string expected) =>
        Assert.Equal(expected, TopicNames.GetKey(topic));

    [Theory]
    [InlineData("SELECT-Anweisung")]
    [InlineData("Group By")]
    public void GetKey_IsIdempotent(string topic) =>
        Assert.Equal(TopicNames.GetKey(topic), TopicNames.GetKey(TopicNames.GetKey(topic)));

    [Theory]
    [InlineData("SELECT", "SELECT")]
    [InlineData("aggregat", "Aggregatfunktionen")]
    [InlineData("GRUPPIERUNG", "GROUP BY")]
    [InlineData("subselect", "Subselects")]
    [InlineData("  SELECT-Anweisung  ", "SELECT-Anweisung")]
    [InlineData("Eigenes   Thema", "Eigenes Thema")]
    public void GetDisplayName_MapsLegacyKeysAndKeepsCustomTopics(string topic, string expected) =>
        Assert.Equal(expected, TopicNames.GetDisplayName(topic));

    [Fact]
    public void AreSame_IgnoresCaseAndWhitespace() =>
        Assert.True(TopicNames.AreSame("SELECT-Anweisung", " select-ANWEISUNG "));
}
