using MediGuard.Detection;

namespace MediGuard.Tests.Detection;

public class JaroWinklerTests
{
    // Reference values from Winkler's papers, widely used to check implementations.
    [Theory]
    [InlineData("MARTHA", "MARHTA", 0.944444, 0.961111)]
    [InlineData("DWAYNE", "DUANE", 0.822222, 0.840000)]
    [InlineData("DIXON", "DICKSONX", 0.766667, 0.813333)]
    public void Matches_published_reference_values(string first, string second, double jaro, double jaroWinkler)
    {
        Assert.Equal(jaro, JaroWinkler.Jaro(first, second), precision: 6);
        Assert.Equal(jaroWinkler, JaroWinkler.Similarity(first, second), precision: 6);
    }

    [Theory]
    [InlineData("DOLO", "DOLO", 1.0)]
    [InlineData("", "", 1.0)]
    [InlineData("", "DOLO", 0.0)]
    [InlineData("ABC", "XYZ", 0.0)]
    public void Handles_identical_empty_and_unrelated_names(string first, string second, double expected)
    {
        Assert.Equal(expected, JaroWinkler.Similarity(first, second), precision: 10);
    }

    [Fact]
    public void Is_symmetric()
    {
        Assert.Equal(
            JaroWinkler.Similarity("ZINCOVIT", "ZINCONIA"),
            JaroWinkler.Similarity("ZINCONIA", "ZINCOVIT"),
            precision: 10);
    }

    [Fact]
    public void Shared_prefix_raises_the_score_above_plain_jaro()
    {
        var jaro = JaroWinkler.Jaro("TELMA", "TELMIKIND");
        var jaroWinkler = JaroWinkler.Similarity("TELMA", "TELMIKIND");

        Assert.True(jaroWinkler > jaro);
    }

    [Fact]
    public void Same_differences_score_higher_at_the_end_than_at_the_start()
    {
        // Both pairs differ by one letter, but only the first keeps the opening letters intact.
        var differentEnding = JaroWinkler.Similarity("CALPOL", "CALPOX");
        var differentStart = JaroWinkler.Similarity("CALPOL", "XALPOL");

        Assert.True(differentEnding > differentStart);
    }

    [Fact]
    public void Rejects_null()
    {
        Assert.Throws<ArgumentNullException>(() => JaroWinkler.Similarity(null!, "DOLO"));
        Assert.Throws<ArgumentNullException>(() => JaroWinkler.Similarity("DOLO", null!));
    }
}
