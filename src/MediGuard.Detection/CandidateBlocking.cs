namespace MediGuard.Detection;

/// <summary>
/// Chooses which pairs in a catalogue are worth comparing in full. Comparing every
/// pair grows with the square of the catalogue size, so pairs are only considered
/// when they share a cheap "block" key: the same first letter, the same first sound,
/// or at least two character bigrams.
/// </summary>
/// <remarks>
/// Blocking trades a small loss of recall for speed: two names that share no
/// starting letter or sound and fewer than two bigrams are never compared. Such
/// pairs are very unlikely to clear the ranking threshold anyway.
/// </remarks>
internal static class CandidateBlocking
{
    private const int MinimumSharedBigrams = 2;

    public static IEnumerable<(int First, int Second)> FindPairs(IReadOnlyList<PreparedName> names)
    {
        var bigramPostings = new Dictionary<string, List<int>>();
        var startPostings = new Dictionary<string, List<int>>();
        var bigramsByName = new List<HashSet<string>>(names.Count);
        var startsByName = new List<string[]>(names.Count);

        for (var i = 0; i < names.Count; i++)
        {
            var bigrams = Bigrams(names[i].Compact);
            var starts = StartKeys(names[i]);
            bigramsByName.Add(bigrams);
            startsByName.Add(starts);

            foreach (var bigram in bigrams)
                AddPosting(bigramPostings, bigram, i);
            foreach (var start in starts)
                AddPosting(startPostings, start, i);
        }

        for (var i = 0; i < names.Count; i++)
        {
            var candidates = new HashSet<int>();

            foreach (var start in startsByName[i])
                candidates.UnionWith(startPostings[start].Where(j => j > i));

            var sharedBigramCounts = new Dictionary<int, int>();
            foreach (var bigram in bigramsByName[i])
            {
                foreach (var j in bigramPostings[bigram])
                {
                    if (j > i)
                        sharedBigramCounts[j] = sharedBigramCounts.GetValueOrDefault(j) + 1;
                }
            }

            foreach (var (j, shared) in sharedBigramCounts)
            {
                // Very short names have fewer than two bigrams; one shared is all they can offer.
                var required = Math.Min(MinimumSharedBigrams, Math.Min(bigramsByName[i].Count, bigramsByName[j].Count));
                if (shared >= required)
                    candidates.Add(j);
            }

            foreach (var j in candidates.Order())
                yield return (i, j);
        }
    }

    private static string[] StartKeys(PreparedName name) =>
        name.SoundKey.Length > 0
            ? [$"letter:{name.Compact[0]}", $"sound:{name.SoundKey[0]}"]
            : [$"letter:{name.Compact[0]}"];

    private static HashSet<string> Bigrams(string compact)
    {
        var bigrams = new HashSet<string>();
        for (var i = 0; i < compact.Length - 1; i++)
            bigrams.Add(compact.Substring(i, 2));
        return bigrams;
    }

    private static void AddPosting(Dictionary<string, List<int>> postings, string key, int index)
    {
        if (!postings.TryGetValue(key, out var list))
            postings[key] = list = [];
        list.Add(index);
    }
}
