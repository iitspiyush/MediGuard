namespace MediGuard.Detection;

/// <summary>
/// Similarity based on shared character n-grams (bigrams by default). Unlike edit
/// distance it is insensitive to where in the name the shared fragments occur,
/// so it catches names built from the same pieces in a different arrangement.
/// </summary>
public static class CharacterNGrams
{
    /// <summary>
    /// Sørensen–Dice coefficient over n-gram multisets: twice the shared n-grams
    /// divided by the total n-grams in both names, from 0 to 1.
    /// </summary>
    public static double DiceSimilarity(string first, string second, int size = 2)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        ArgumentOutOfRangeException.ThrowIfLessThan(size, 1);

        // Too short to form a single n-gram: only an exact match says anything useful.
        if (first.Length < size || second.Length < size)
            return string.Equals(first, second, StringComparison.Ordinal) ? 1.0 : 0.0;

        var remaining = new Dictionary<string, int>();
        for (var i = 0; i <= first.Length - size; i++)
        {
            var gram = first.Substring(i, size);
            remaining[gram] = remaining.GetValueOrDefault(gram) + 1;
        }

        // Each n-gram in the first name can be matched at most once.
        var shared = 0;
        for (var i = 0; i <= second.Length - size; i++)
        {
            var gram = second.Substring(i, size);
            if (remaining.GetValueOrDefault(gram) > 0)
            {
                remaining[gram]--;
                shared++;
            }
        }

        var total = (first.Length - size + 1) + (second.Length - size + 1);
        return 2.0 * shared / total;
    }
}
