using MediGuard.Detection;

namespace MediGuard.Tests.Detection;

/// <summary>
/// Regression guard on the published Indian LASA pairs (Naik et al. 2009, see
/// benchmarks/). The floors sit just under the measured results so that a change
/// which loses known confusable pairs fails the build. Full figures come from
/// <c>dotnet run benchmarks/evaluate.cs</c>.
/// </summary>
public class PublishedPairsBenchmarkTests
{
    private static readonly List<(MedicineProfile A, MedicineProfile B)> Pairs = LoadPairs();
    private static readonly List<MedicineProfile> Names = Pairs
        .SelectMany(p => new[] { p.A, p.B })
        .DistinctBy(p => p.Name.ToUpperInvariant())
        .ToList();

    private static readonly DetectionOptions Defaults = new();

    [Fact]
    public void Catalogue_review_at_the_default_cut_off_finds_at_least_three_quarters_of_published_pairs()
    {
        var detector = new LasaDetector(Defaults);
        var flagged = detector.FindPairs(Catalogue())
            .Select(p => Key(Names[p.FirstMedicineId].Name, Names[p.SecondMedicineId].Name))
            .ToHashSet();

        var positives = Pairs.Select(p => Key(p.A.Name, p.B.Name)).ToHashSet();
        var truePositives = flagged.Count(positives.Contains);

        // Measured: 29 of 38 found (recall 0.76), 35 flagged (precision lower bound 0.83).
        Assert.True(truePositives >= 29, $"Only {truePositives} of {positives.Count} published pairs were flagged.");
        Assert.True(truePositives / (double)flagged.Count >= 0.80, $"{flagged.Count} pairs flagged for {truePositives} true positives.");
    }

    [Fact]
    public void Screening_ranks_the_published_partner_in_the_top_ten_for_nearly_every_query()
    {
        var detector = new LasaDetector(new DetectionOptions { ScreeningMinimumScore = 0, MaxScreeningResults = 10 });
        var catalogue = Catalogue();
        var queries = 0;
        var found = 0;

        foreach (var (a, b) in Pairs)
        {
            foreach (var (query, partner) in new[] { (a, b), (b, a) })
            {
                queries++;
                var others = catalogue.Where(e => !SameName(e.Profile, query)).ToList();
                if (detector.Screen(query, others).Any(m => SameName(Names[m.MedicineId], partner)))
                    found++;
            }
        }

        // Measured: 73 of 76 (Recall@10 = 0.96).
        Assert.True(found >= 72, $"Partner in the top ten for {found} of {queries} queries.");
    }

    [Fact]
    public void Blocking_loses_no_pair_that_would_reach_the_screening_cut_off()
    {
        var detector = new LasaDetector(new DetectionOptions { ReviewMinimumScore = Defaults.ScreeningMinimumScore });
        var catalogue = Catalogue();

        var blocked = detector.FindPairs(catalogue).Select(p => (p.FirstMedicineId, p.SecondMedicineId)).ToHashSet();

        var exhaustive = new HashSet<(int, int)>();
        var screener = new LasaDetector(new DetectionOptions { ScreeningMinimumScore = Defaults.ScreeningMinimumScore, MaxScreeningResults = catalogue.Count });
        for (var i = 0; i < catalogue.Count; i++)
        {
            foreach (var match in screener.Screen(catalogue[i].Profile, catalogue.Skip(i + 1)))
                exhaustive.Add((i, match.MedicineId));
        }

        Assert.Equal(exhaustive.Order(), blocked.Order());
    }

    private static List<CatalogueEntry> Catalogue() =>
        Names.Select((profile, i) => new CatalogueEntry(i, profile)).ToList();

    private static bool SameName(MedicineProfile first, MedicineProfile second) =>
        first.Name.Equals(second.Name, StringComparison.OrdinalIgnoreCase);

    private static string Key(string a, string b) =>
        string.Compare(a, b, StringComparison.OrdinalIgnoreCase) < 0
            ? $"{a.ToUpperInvariant()}|{b.ToUpperInvariant()}"
            : $"{b.ToUpperInvariant()}|{a.ToUpperInvariant()}";

    private static List<(MedicineProfile, MedicineProfile)> LoadPairs()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Detection", "naik-2009-lasa-pairs.csv");
        return File.ReadLines(path)
            .Skip(1)
            .Select(line => line.Split(','))
            .Select(f => (new MedicineProfile(f[0], Ingredients(f[1])), new MedicineProfile(f[2], Ingredients(f[3]))))
            .ToList();
    }

    private static string[] Ingredients(string field) =>
        field.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
