using MediGuard.Detection;

namespace MediGuard.Tests.Detection;

public class CharacterNGramsTests
{
    [Fact]
    public void Matches_the_textbook_dice_example()
    {
        // NI IG GH HT vs NA AC CH HT: one shared bigram out of eight.
        Assert.Equal(0.25, CharacterNGrams.DiceSimilarity("NIGHT", "NACHT"), precision: 10);
    }

    [Theory]
    [InlineData("DOLO", "DOLO", 1.0)]
    [InlineData("ABC", "XYZ", 0.0)]
    [InlineData("A", "A", 1.0)]
    [InlineData("A", "AB", 0.0)]
    [InlineData("", "", 1.0)]
    public void Handles_identical_unrelated_and_short_names(string first, string second, double expected)
    {
        Assert.Equal(expected, CharacterNGrams.DiceSimilarity(first, second), precision: 10);
    }

    [Fact]
    public void Counts_repeated_bigrams_only_as_often_as_they_occur()
    {
        // AA appears three times in AAAA but once in AA, so only one match counts.
        Assert.Equal(0.5, CharacterNGrams.DiceSimilarity("AAAA", "AA"), precision: 10);
    }

    [Fact]
    public void Rewards_shared_fragments_regardless_of_position()
    {
        // Same two halves, swapped: edit distance sees little in common, bigrams see a lot.
        var bigram = CharacterNGrams.DiceSimilarity("CALPOL", "POLCAL");
        var levenshtein = Levenshtein.Similarity("CALPOL", "POLCAL");

        Assert.True(bigram > levenshtein);
    }

    [Fact]
    public void Supports_other_gram_sizes()
    {
        // Trigrams: DOL OLO vs DOL OLA, one shared out of four.
        Assert.Equal(0.5, CharacterNGrams.DiceSimilarity("DOLO", "DOLA", size: 3), precision: 10);
    }

    [Fact]
    public void Rejects_invalid_arguments()
    {
        Assert.Throws<ArgumentNullException>(() => CharacterNGrams.DiceSimilarity(null!, "DOLO"));
        Assert.Throws<ArgumentOutOfRangeException>(() => CharacterNGrams.DiceSimilarity("DOLO", "DOLA", size: 0));
    }
}
