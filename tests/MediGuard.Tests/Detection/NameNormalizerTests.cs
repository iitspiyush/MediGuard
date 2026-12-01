using MediGuard.Detection;

namespace MediGuard.Tests.Detection;

public class NameNormalizerTests
{
    [Theory]
    [InlineData("Dolo-650 Tablet", "DOLO")]
    [InlineData("Calpol 500mg Tab", "CALPOL")]
    [InlineData("Tab. Telma 40", "TELMA")]
    [InlineData("Zincovit Syrup 200 ml", "ZINCOVIT")]
    [InlineData("Betadine 5% w/v Solution", "BETADINE")]
    [InlineData("Crocin 120mg/5ml Suspension", "CROCIN")]
    [InlineData("Shelcal 500 MG", "SHELCAL")]
    [InlineData("Deriphyllin 2.5 mcg Inj", "DERIPHYLLIN")]
    public void Removes_strength_and_dosage_form(string input, string expected)
    {
        Assert.Equal(expected, NameNormalizer.Normalize(input));
    }

    [Theory]
    [InlineData("Augmentin 625 Duo", "AUGMENTIN DUO")]
    [InlineData("Pan-D Capsule", "PAN D")]
    [InlineData("Glycomet SR 500", "GLYCOMET SR")]
    [InlineData("Neurobion Forte", "NEUROBION FORTE")]
    public void Keeps_modifiers_that_distinguish_products(string input, string expected)
    {
        Assert.Equal(expected, NameNormalizer.Normalize(input));
    }

    [Fact]
    public void Keeps_digits_that_are_part_of_a_word()
    {
        Assert.Equal("VITAMIN D3", NameNormalizer.Normalize("Vitamin D3 60000 IU"));
    }

    [Fact]
    public void Does_not_mistake_a_following_word_for_a_unit()
    {
        // "650 Gel" must not be read as "650 g" + "el".
        Assert.Equal("VOLINI", NameNormalizer.Normalize("Volini 650 Gel"));
    }

    [Fact]
    public void Collapses_punctuation_and_extra_whitespace()
    {
        Assert.Equal("ECOSPRIN AV", NameNormalizer.Normalize("  ecosprin-AV   75 "));
    }

    [Fact]
    public void Keeps_form_words_when_they_are_the_whole_name()
    {
        Assert.Equal("GEL", NameNormalizer.Normalize("Gel"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("500 mg")]
    public void Returns_empty_when_no_name_remains(string input)
    {
        Assert.Equal(string.Empty, NameNormalizer.Normalize(input));
    }

    [Fact]
    public void Rejects_null()
    {
        Assert.Throws<ArgumentNullException>(() => NameNormalizer.Normalize(null!));
    }
}
