using MediGuard.Detection;

namespace MediGuard.Tests.Detection;

public class LasaDetectorTests
{
    private static readonly CatalogueEntry[] Catalogue =
    [
        new(1, new MedicineProfile("Losar 50", ["Losartan"], "Tablet", "50 mg")),
        new(2, new MedicineProfile("Losacar 50", ["Losartan"], "Tablet", "50 mg")),
        new(3, new MedicineProfile("Lasix 40", ["Furosemide"], "Tablet", "40 mg")),
        new(4, new MedicineProfile("Amlong 5", ["Amlodipine"], "Tablet", "5 mg")),
        new(5, new MedicineProfile("Taxim 1g Inj", ["Cefotaxime"], "Injection", "1 g")),
        new(6, new MedicineProfile("Taxim-O 200", ["Cefixime"], "Tablet", "200 mg")),
        new(7, new MedicineProfile("Dolo 650", ["Paracetamol"], "Tablet", "650 mg")),
        new(8, new MedicineProfile("Dolo 500", ["Paracetamol"], "Tablet", "500 mg")),
        new(9, new MedicineProfile("Telma 40", ["Telmisartan"], "Tablet", "40 mg")),
        new(10, new MedicineProfile("Phenac", ["Aceclofenac"], "Tablet")),
    ];

    private static LasaDetector CreateDetector(double minimumScore = 0.70) =>
        new(new DetectionOptions { ScreeningMinimumScore = minimumScore, ReviewMinimumScore = minimumScore, MaxScreeningResults = 50 });

    [Fact]
    public void Screening_ranks_the_closest_existing_names_first()
    {
        var results = CreateDetector().Screen(new MedicineProfile("Losarin", ["Valsartan"]), Catalogue);

        Assert.NotEmpty(results);
        Assert.Equal(1, results[0].MedicineId);
        Assert.Contains(results, r => r.MedicineId == 2);
        Assert.DoesNotContain(results, r => r.MedicineId == 4);
        Assert.True(results.Zip(results.Skip(1)).All(p => p.First.Match.Score >= p.Second.Match.Score));
    }

    [Fact]
    public void Screening_an_existing_brand_name_finds_it_with_the_top_score()
    {
        var result = CreateDetector().Screen(new MedicineProfile("TELMA", ["Amlodipine"]), Catalogue)[0];

        Assert.Equal(9, result.MedicineId);
        Assert.Equal(1.0, result.Match.Score);
        Assert.Contains(result.Match.Reasons, r => r.Contains("identical"));
        Assert.Contains(result.Match.Reasons, r => r.Contains("No active ingredients in common"));
    }

    [Fact]
    public void Sound_alike_names_are_found_even_when_spelling_differs()
    {
        var result = Assert.Single(CreateDetector().Screen(new MedicineProfile("Fenak", []), Catalogue));

        Assert.Equal(10, result.MedicineId);
        Assert.True(result.Match.Basis.HasFlag(MatchBasis.SoundAlike));
        Assert.Contains(result.Match.Reasons, r => r.Contains("same sound key (FENAK)"));
        Assert.Contains(result.Match.Reasons, r => r.Contains("Ingredient information is missing"));
    }

    [Fact]
    public void Score_is_the_stronger_of_the_look_alike_and_sound_alike_signals()
    {
        var match = CreateDetector(0).Screen(new MedicineProfile("Phenac", []), [Catalogue[9]])[0].Match;
        var name = match.Name;

        Assert.Equal((name.LevenshteinSimilarity + name.JaroWinklerSimilarity + name.BigramSimilarity) / 3, match.OrthographicScore, precision: 10);
        Assert.Equal(Math.Max(match.OrthographicScore, match.PhoneticScore!.Value), match.Score, precision: 10);
    }

    [Fact]
    public void Screening_rejects_a_name_with_nothing_to_compare()
    {
        Assert.Throws<ArgumentException>(() => CreateDetector().Screen(new MedicineProfile("500 mg", []), Catalogue));
    }

    [Fact]
    public void Catalogue_review_finds_known_style_pairs_and_explains_them()
    {
        var pairs = CreateDetector().FindPairs(Catalogue);

        var losar = Assert.Single(pairs, p => (p.FirstMedicineId, p.SecondMedicineId) == (1, 2));
        Assert.Contains(losar.Match.Reasons, r => r.Contains("begin with \"LOSA\""));
        Assert.Contains(losar.Match.Reasons, r => r.Contains("Same active ingredients (LOSARTAN)"));

        var taxim = Assert.Single(pairs, p => (p.FirstMedicineId, p.SecondMedicineId) == (5, 6));
        Assert.Contains(taxim.Match.Reasons, r => r.Contains("No active ingredients in common"));
        Assert.Contains(taxim.Match.Reasons, r => r.Contains("Different dosage forms (Injection vs Tablet)"));
    }

    [Fact]
    public void Strength_variants_of_one_brand_are_reported()
    {
        var pairs = CreateDetector().FindPairs(Catalogue);

        var dolo = Assert.Single(pairs, p => (p.FirstMedicineId, p.SecondMedicineId) == (7, 8));
        Assert.Contains(dolo.Match.Reasons, r => r.Contains("Different strengths (650 mg vs 500 mg)"));
    }

    [Fact]
    public void Duplicate_listings_of_the_same_product_are_not_reported()
    {
        CatalogueEntry[] catalogue =
        [
            new(1, new MedicineProfile("Dolo 650 Tablet", ["Paracetamol"], "Tablet", "650 mg")),
            new(2, new MedicineProfile("DOLO-650", ["paracetamol"], "Tab", "650mg")),
        ];

        Assert.Empty(CreateDetector().FindPairs(catalogue));
    }

    [Fact]
    public void Blocking_finds_the_same_pairs_as_comparing_every_pair()
    {
        // Low threshold so many pairs qualify and blocking gaps would show.
        var detector = CreateDetector(0.5);

        var blocked = detector.FindPairs(Catalogue)
            .Select(p => (p.FirstMedicineId, p.SecondMedicineId))
            .ToHashSet();

        var exhaustive = new HashSet<(int, int)>();
        for (var i = 0; i < Catalogue.Length; i++)
        {
            foreach (var match in detector.Screen(Catalogue[i].Profile, Catalogue[(i + 1)..]))
                exhaustive.Add((Catalogue[i].MedicineId, match.MedicineId));
        }

        Assert.Equal(exhaustive.Order(), blocked.Order());
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(1.1)]
    public void Rejects_an_out_of_range_threshold(double minimumScore)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new LasaDetector(new DetectionOptions { ReviewMinimumScore = minimumScore }));
    }
}
