using TextSnip.Core;

namespace TextSnip.Core.Tests;

public class TextFixerTests
{
    [Theory]
    [InlineData("hola , amigo", "hola, amigo")]
    [InlineData("¿ Qué tal ?", "¿Qué tal?")]
    [InlineData("( entre paréntesis )", "(entre paréntesis)")]
    [InlineData("fin de frase .", "fin de frase.")]
    [InlineData("uno,dos;tres", "uno, dos; tres")]
    [InlineData("Terminó.Luego siguió", "Terminó. Luego siguió")]
    [InlineData("Nota : importante", "Nota: importante")]
    public void FixPunctuation_fixes_spacing(string input, string expected)
    {
        Assert.Equal(expected, TextFixer.FixPunctuation(input));
    }

    [Theory]
    [InlineData("Cuesta 1,5 euros")]
    [InlineData("Son las 10:30")]
    [InlineData("Made in the U.S.A today")]
    [InlineData("y entonces ... nada")]
    [InlineData("visita www.example.com hoy")]
    public void FixPunctuation_leaves_numbers_abbreviations_and_ellipses_alone(string input)
    {
        Assert.Equal(input, TextFixer.FixPunctuation(input));
    }

    [Fact]
    public void FixPunctuation_keeps_line_breaks()
    {
        Assert.Equal("uno,\ndos.", TextFixer.FixPunctuation("uno ,\ndos ."));
    }

    [Theory]
    [InlineData("cancion", new[] { "canción", "cansino" }, "canción")]
    [InlineData("Cancion", new[] { "canción" }, "Canción")]
    [InlineData("CANCION", new[] { "canción" }, "CANCIÓN")]
    [InlineData("nino", new[] { "nido", "niño" }, "niño")]
    [InlineData("vvindow", new[] { "window" }, "window")]
    [InlineData("rnodern", new[] { "modern" }, "modern")]
    [InlineData("heIlo", new[] { "hello" }, "hello")]
    [InlineData("c0mputer", new[] { "computer" }, "computer")]
    public void ChooseCorrection_takes_accent_and_ocr_fixes(string word, string[] suggestions, string expected)
    {
        Assert.Equal(expected, TextFixer.ChooseCorrection(word, suggestions));
    }

    [Theory]
    [InlineData("Zelda", new[] { "Selda", "Celda" })] // a name the dictionary does not know
    [InlineData("kubectl", new[] { "kubect", "cubecto" })] // a technical word
    [InlineData("gato", new[] { "pato", "dato" })] // a real but different word
    [InlineData("cat", new[] { "eat" })] // one confusable letter in a short word
    [InlineData("1234", new[] { "1235" })] // not a word
    [InlineData("hola", new string[0])]
    public void ChooseCorrection_leaves_other_words_alone(string word, string[] suggestions)
    {
        Assert.Null(TextFixer.ChooseCorrection(word, suggestions));
    }

    [Fact]
    public void Apply_replaces_from_the_end_so_positions_stay_valid()
    {
        var text = "la cancion del nino";
        var result = TextFixer.Apply(text, [new(3, 7, "canción"), new(15, 4, "niño")]);

        Assert.Equal("la canción del niño", result);
    }

    [Theory]
    [InlineData("vvindow", "window")]
    [InlineData("shovvs", "shows")]
    [InlineData("heIlo", "hello")]
    [InlineData("rnodern", "modern")]
    [InlineData("c0mputer", "computer")]
    [InlineData("Ia", "la")] // I and l look the same on screen
    [InlineData("Ios", "los")]
    [InlineData("l0s", null)] // too short to guess anything else
    public void OcrVariants_include_the_intended_word(string word, string? expected)
    {
        var variants = TextFixer.OcrVariants(word).ToList();

        if (expected is null)
        {
            Assert.Empty(variants);
        }
        else
        {
            Assert.Contains(expected, variants);
            Assert.DoesNotContain(word, variants);
        }
    }

    [Fact]
    public void MixedWords_finds_words_with_digits_inside()
    {
        var text = "the c0mputer from 2024 runs Windows10 and mp3";

        var words = TextFixer.MixedWords(text).Select(w => text.Substring(w.Start, w.Length));

        Assert.Equal(["c0mputer", "Windows10"], words);
    }

    [Theory]
    [InlineData("Ia", "la", "la")] // the capital I was really a lowercase l
    [InlineData("Cancion", "canción", "Canción")]
    [InlineData("CANCION", "canción", "CANCIÓN")]
    public void MatchCase_keeps_real_capitals_only(string word, string suggestion, string expected)
    {
        Assert.Equal(expected, TextFixer.MatchCase(word, suggestion));
    }

    [Fact]
    public void RemoveAccents_keeps_the_base_letters()
    {
        Assert.Equal("cancion nino Uber", TextFixer.RemoveAccents("canción niño Über"));
    }
}
