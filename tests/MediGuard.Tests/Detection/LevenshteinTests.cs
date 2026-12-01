using MediGuard.Detection;

namespace MediGuard.Tests.Detection;

public class LevenshteinTests
{
    [Theory]
    [InlineData("KITTEN", "SITTING", 3)]
    [InlineData("FLAW", "LAWN", 2)]
    [InlineData("DOLO", "DOLO", 0)]
    [InlineData("", "TELMA", 5)]
    [InlineData("TELMA", "", 5)]
    [InlineData("", "", 0)]
    [InlineData("LOSAR", "LOSACAR", 2)]
    public void Distance_counts_single_character_edits(string source, string target, int expected)
    {
        Assert.Equal(expected, Levenshtein.Distance(source, target));
    }

    [Fact]
    public void Distance_is_symmetric()
    {
        Assert.Equal(
            Levenshtein.Distance("AMLONG", "AMLOKIND"),
            Levenshtein.Distance("AMLOKIND", "AMLONG"));
    }

    [Fact]
    public void Similarity_scales_distance_by_the_longer_name()
    {
        // 3 edits over 7 characters.
        Assert.Equal(1 - 3.0 / 7, Levenshtein.Similarity("KITTEN", "SITTING"), precision: 10);
    }

    [Theory]
    [InlineData("DOLO", "DOLO", 1.0)]
    [InlineData("", "", 1.0)]
    [InlineData("ABC", "XYZ", 0.0)]
    [InlineData("", "ABC", 0.0)]
    public void Similarity_is_bounded_between_zero_and_one(string source, string target, double expected)
    {
        Assert.Equal(expected, Levenshtein.Similarity(source, target), precision: 10);
    }

    [Fact]
    public void Similar_names_score_higher_than_unrelated_names()
    {
        Assert.True(Levenshtein.Similarity("LOSAR", "LOSACAR") > Levenshtein.Similarity("LOSAR", "AMLONG"));
    }

    [Fact]
    public void Rejects_null()
    {
        Assert.Throws<ArgumentNullException>(() => Levenshtein.Distance(null!, "DOLO"));
        Assert.Throws<ArgumentNullException>(() => Levenshtein.Distance("DOLO", null!));
    }
}
