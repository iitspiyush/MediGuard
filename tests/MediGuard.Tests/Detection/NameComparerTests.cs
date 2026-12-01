using MediGuard.Detection;

namespace MediGuard.Tests.Detection;

public class NameComparerTests
{
    [Fact]
    public void Same_product_written_differently_is_identical_on_every_signal()
    {
        var result = NameComparer.Compare("Dolo 650 Tablet", "DOLO-650");

        Assert.Equal("DOLO", result.FirstName);
        Assert.Equal("DOLO", result.SecondName);
        Assert.Equal(0, result.EditDistance);
        Assert.Equal(1.0, result.LevenshteinSimilarity);
        Assert.Equal(1.0, result.JaroWinklerSimilarity);
        Assert.Equal(1.0, result.BigramSimilarity);
        Assert.Equal(1.0, result.PhoneticSimilarity);
    }

    [Fact]
    public void Ignores_spacing_and_hyphenation_but_reports_the_normalized_names()
    {
        var result = NameComparer.Compare("Pan-D Capsule", "PanD 40");

        Assert.Equal("PAN D", result.FirstName);
        Assert.Equal("PAND", result.SecondName);
        Assert.Equal(0, result.EditDistance);
    }

    [Fact]
    public void Names_that_sound_alike_score_higher_phonetically_than_orthographically()
    {
        var result = NameComparer.Compare("Phenac", "Fenak");

        Assert.Equal("FENAK", result.FirstPhoneticKey);
        Assert.Equal(result.FirstPhoneticKey, result.SecondPhoneticKey);
        Assert.Equal(1.0, result.PhoneticSimilarity);
        Assert.True(result.LevenshteinSimilarity < 1.0);
    }

    [Fact]
    public void Closer_names_score_higher_on_every_signal()
    {
        var close = NameComparer.Compare("Losar", "Losacar");
        var distant = NameComparer.Compare("Losar", "Amlong");

        Assert.True(close.LevenshteinSimilarity > distant.LevenshteinSimilarity);
        Assert.True(close.JaroWinklerSimilarity > distant.JaroWinklerSimilarity);
        Assert.True(close.BigramSimilarity > distant.BigramSimilarity);
        Assert.True(close.PhoneticSimilarity > distant.PhoneticSimilarity);
    }

    [Fact]
    public void Phonetic_signal_is_absent_when_a_name_has_no_latin_letters()
    {
        var result = NameComparer.Compare("डोलो", "Dolo");

        Assert.Equal("डोलो", result.FirstName);
        Assert.Null(result.PhoneticSimilarity);
    }

    [Theory]
    [InlineData("")]
    [InlineData("500 mg")]
    [InlineData("650")]
    public void Rejects_input_without_a_medicine_name(string input)
    {
        var error = Assert.Throws<ArgumentException>(() => NameComparer.Compare(input, "Dolo"));
        Assert.Equal("first", error.ParamName);
    }

    [Fact]
    public void Rejects_null()
    {
        Assert.Throws<ArgumentNullException>(() => NameComparer.Compare("Dolo", null!));
    }
}
