using TextSnip.Core;

namespace TextSnip.Core.Tests;

public class GoogleTranslateResponseTests
{
    [Fact]
    public void Parse_joins_every_sentence_and_reads_the_detected_language()
    {
        const string json = """
            [[["Hola. ","Hello. ",null,null,10],["¿Qué tal?","How are you?",null,null,10]],null,"en",null,null,null,1,[],[["en"],null,[1],["en"]]]
            """;

        var result = GoogleTranslateResponse.Parse(json);

        Assert.Equal("Hola. ¿Qué tal?", result.Text);
        Assert.Equal("en", result.SourceLanguage);
    }

    [Fact]
    public void Parse_skips_entries_without_text()
    {
        const string json = """[[["Uno ","One ",null],[null,null,"Uno"],["dos","two",null]],null,"en"]""";

        var result = GoogleTranslateResponse.Parse(json);

        Assert.Equal("Uno dos", result.Text);
    }

    [Fact]
    public void Parse_allows_a_missing_language()
    {
        var result = GoogleTranslateResponse.Parse("""[[["Hola","Hello"]]]""");

        Assert.Equal("Hola", result.Text);
        Assert.Null(result.SourceLanguage);
    }

    [Theory]
    [InlineData("")]
    [InlineData("<html>Too many requests</html>")]
    [InlineData("{\"error\":1}")]
    [InlineData("[]")]
    public void Parse_rejects_unexpected_answers(string json)
    {
        Assert.Throws<FormatException>(() => GoogleTranslateResponse.Parse(json));
    }
}
