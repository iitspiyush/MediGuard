namespace MediGuard.Detection;

/// <summary>
/// Chooses which pairs in a catalogue are worth comparing in full. Comparing every
/// pair grows with the square of the catalogue size, so pairs are only considered
/// when they share a cheap "block" key: the same first letter, the same first sound,
/// or at least two character bigrams.
/// </summary>
/// <remarks>
/// Blocking trades a small loss of recall for speed: two names that share no
/// starting letter or sound and fewer than two bigrams are never compared. On the
/// published-pair benchmark the only pairs it skips score 0.43, far below either
/// cut-off (docs/detection-evaluation.md). The index is read-only once built, so
/// several threads can query it at the same time.
/// </remarks>
internal sealed class CandidateBlocking
{
    private const int MinimumSharedBigrams = 2;

    private readonly Dictionary<string, List<int>> _bigramPostings = [];
    private readonly Dictionary<string, List<int>> _startPostings = [];
    private readonly List<HashSet<string>> _bigramsByName;
    private readonly List<string[]> _startsByName;

    public CandidateBlocking(IReadOnlyList<PreparedName> names)
    {
        _bigramsByName = new List<HashSet<string>>(names.Count);
        _startsByName = new List<string[]>(names.Count);

        for (var i = 0; i < names.Count; i++)
        {
            var bigrams = Bigrams(names[i].Compact);
            var starts = StartKeys(names[i]);
            _bigramsByName.Add(bigrams);
            _startsByName.Add(starts);

            foreach (var bigram in bigrams)
                AddPosting(_bigramPostings, bigram, i);
            foreach (var start in starts)
                AddPosting(_startPostings, start, i);
        }
    }

    /// <summary>Indexes j &gt; i (in ascending order) that should be compared with name i.</summary>
    public IReadOnlyList<int> CandidatesAfter(int i)
    {
        var candidates = new HashSet<int>();

        foreach (var start in _startsByName[i])
            candidates.UnionWith(_startPostings[start].Where(j => j > i));

        var sharedBigramCounts = new Dictionary<int, int>();
        foreach (var bigram in _bigramsByName[i])
        {
            foreach (var j in _bigramPostings[bigram])
            {
                if (j > i)
                    sharedBigramCounts[j] = sharedBigramCounts.GetValueOrDefault(j) + 1;
            }
        }

        foreach (var (j, shared) in sharedBigramCounts)
        {
            // Very short names have fewer than two bigrams; one shared is all they can offer.
            var required = Math.Min(MinimumSharedBigrams, Math.Min(_bigramsByName[i].Count, _bigramsByName[j].Count));
            if (shared >= required)
                candidates.Add(j);
        }

        return candidates.Order().ToList();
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
