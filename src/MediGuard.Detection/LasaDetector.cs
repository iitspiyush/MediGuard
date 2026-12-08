namespace MediGuard.Detection;

public sealed class LasaDetector
{
    private readonly DetectionOptions _options;

    public LasaDetector(DetectionOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentOutOfRangeException.ThrowIfNegative(options.ScreeningMinimumScore);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(options.ScreeningMinimumScore, 1.0);
        ArgumentOutOfRangeException.ThrowIfNegative(options.ReviewMinimumScore);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(options.ReviewMinimumScore, 1.0);
        ArgumentOutOfRangeException.ThrowIfLessThan(options.MaxScreeningResults, 1);

        _options = options;
    }

    public IReadOnlyList<CandidateMatch> Screen(MedicineProfile proposed, IEnumerable<CatalogueEntry> catalogue)
    {
        ArgumentNullException.ThrowIfNull(proposed);
        ArgumentNullException.ThrowIfNull(catalogue);

        var proposedName = PreparedName.Create(proposed.Name)
            ?? throw new ArgumentException($"'{proposed.Name}' does not contain a medicine name to screen.", nameof(proposed));


        var matches = new List<CandidateMatch>();
        foreach (var entry in catalogue)
        {
            var existingName = PreparedName.Create(entry.Profile.Name);
            if (existingName is null)
                continue;

            var match = Evaluate(proposedName, proposed, existingName, entry.Profile, _options.ScreeningMinimumScore);
            if (match is not null)
                matches.Add(new CandidateMatch(entry.MedicineId, match));
        }

        return matches
            .OrderByDescending(m => m.Match.Score)
            .ThenBy(m => m.Match.Name.SecondName, StringComparer.Ordinal)
            .Take(_options.MaxScreeningResults)
            .ToList();
    }

    public IReadOnlyList<CandidatePair> FindPairs(IReadOnlyList<CatalogueEntry> catalogue)
    {
        ArgumentNullException.ThrowIfNull(catalogue);

        var entries = new List<(CatalogueEntry Entry, PreparedName Name)>(catalogue.Count);
        foreach (var entry in catalogue)
        {
            var name = PreparedName.Create(entry.Profile.Name);
            if (name is not null)
                entries.Add((entry, name));
        }


        var index = new CandidateBlocking(entries.Select(e => e.Name).ToList());
        var rows = new List<CandidatePair>[entries.Count];
        Parallel.For(0, entries.Count, i =>
        {
            var (first, firstName) = entries[i];
            var row = new List<CandidatePair>();
            foreach (var j in index.CandidatesAfter(i))
            {
                var (second, secondName) = entries[j];
                var match = Evaluate(firstName, first.Profile, secondName, second.Profile, _options.ReviewMinimumScore);
                if (match is not null && !IsDuplicateListing(match))
                    row.Add(new CandidatePair(first.MedicineId, second.MedicineId, match));
            }
            rows[i] = row;
        });

        return rows.SelectMany(row => row).OrderByDescending(p => p.Match.Score).ToList();
    }

    private static LasaMatch? Evaluate(
        PreparedName firstName, MedicineProfile first, PreparedName secondName, MedicineProfile second, double minimumScore)
    {
        var name = NameComparer.Compare(firstName, secondName);

        var orthographic = (name.LevenshteinSimilarity + name.JaroWinklerSimilarity + name.BigramSimilarity) / 3;
        var phonetic = name.PhoneticSimilarity;
        var score = Math.Max(orthographic, phonetic ?? 0);

        if (score < minimumScore)
            return null;

        var basis = MatchBasis.None;
        if (orthographic >= minimumScore)
            basis |= MatchBasis.LookAlike;
        if (phonetic >= minimumScore)
            basis |= MatchBasis.SoundAlike;

        var context = ContextComparer.Compare(first, second);
        var reasons = MatchExplainer.Explain(name, context, basis, first, second);

        return new LasaMatch(name, context, orthographic, phonetic, score, basis, reasons);
    }


    private static bool IsDuplicateListing(LasaMatch match) =>
        match.Name.EditDistance == 0
        && match.Context.IngredientOverlap == 1
        && match.Context.SameDosageForm != false
        && match.Context.SameStrength != false;
}
