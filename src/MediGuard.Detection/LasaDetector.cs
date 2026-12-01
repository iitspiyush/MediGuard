namespace MediGuard.Detection;

/// <summary>
/// Finds and ranks look-alike / sound-alike medicine names, either for one proposed
/// name against a catalogue (brand screening) or within a catalogue (hospital review).
/// </summary>
/// <remarks>
/// Ranking score = max(orthographic, phonetic), where orthographic is the mean of the
/// Levenshtein, Jaro-Winkler and bigram similarities. A pair is a LASA concern if it
/// looks alike <em>or</em> sounds alike, so the stronger of the two drives the rank.
/// The score orders candidates for human review; it is not a validated risk measure.
/// </remarks>
public sealed class LasaDetector
{
    private readonly DetectionOptions _options;

    public LasaDetector(DetectionOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentOutOfRangeException.ThrowIfNegative(options.MinimumScore);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(options.MinimumScore, 1.0);
        ArgumentOutOfRangeException.ThrowIfLessThan(options.MaxScreeningResults, 1);

        _options = options;
    }

    public IReadOnlyList<CandidateMatch> Screen(MedicineProfile proposed, IEnumerable<CatalogueEntry> catalogue)
    {
        ArgumentNullException.ThrowIfNull(proposed);
        ArgumentNullException.ThrowIfNull(catalogue);

        var proposedName = PreparedName.Create(proposed.Name)
            ?? throw new ArgumentException($"'{proposed.Name}' does not contain a medicine name to screen.", nameof(proposed));

        // Every existing name is compared: screening one name is linear in catalogue
        // size, and missing a match matters more here than a few milliseconds.
        var matches = new List<CandidateMatch>();
        foreach (var entry in catalogue)
        {
            var existingName = PreparedName.Create(entry.Profile.Name);
            if (existingName is null)
                continue;

            var match = Evaluate(proposedName, proposed, existingName, entry.Profile);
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

        var pairs = new List<CandidatePair>();
        foreach (var (i, j) in CandidateBlocking.FindPairs(entries.Select(e => e.Name).ToList()))
        {
            var (first, firstName) = entries[i];
            var (second, secondName) = entries[j];

            var match = Evaluate(firstName, first.Profile, secondName, second.Profile);
            if (match is not null && !IsDuplicateListing(match))
                pairs.Add(new CandidatePair(first.MedicineId, second.MedicineId, match));
        }

        return pairs.OrderByDescending(p => p.Match.Score).ToList();
    }

    private LasaMatch? Evaluate(PreparedName firstName, MedicineProfile first, PreparedName secondName, MedicineProfile second)
    {
        var name = NameComparer.Compare(firstName, secondName);

        var orthographic = (name.LevenshteinSimilarity + name.JaroWinklerSimilarity + name.BigramSimilarity) / 3;
        var phonetic = name.PhoneticSimilarity;
        var score = Math.Max(orthographic, phonetic ?? 0);

        if (score < _options.MinimumScore)
            return null;

        var basis = MatchBasis.None;
        if (orthographic >= _options.MinimumScore)
            basis |= MatchBasis.LookAlike;
        if (phonetic >= _options.MinimumScore)
            basis |= MatchBasis.SoundAlike;

        var context = ContextComparer.Compare(first, second);
        var reasons = MatchExplainer.Explain(name, context, basis, first, second);

        return new LasaMatch(name, context, orthographic, phonetic, score, basis, reasons);
    }

    // The same product listed twice (same name, same ingredients, no known difference in
    // form or strength) is a catalogue data issue, not a LASA pair. Strength and form
    // variants of one brand are kept: picking the wrong one is a real error.
    private static bool IsDuplicateListing(LasaMatch match) =>
        match.Name.EditDistance == 0
        && match.Context.IngredientOverlap == 1
        && match.Context.SameDosageForm != false
        && match.Context.SameStrength != false;
}
