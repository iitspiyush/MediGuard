namespace MediGuard.Detection;

/// <summary>
/// Jaro similarity with Winkler's prefix adjustment. Names that share their
/// opening letters score higher, which suits medicine names: the start of a
/// word is what readers and listeners rely on most.
/// </summary>
public static class JaroWinkler
{
    private const double PrefixScale = 0.1;
    private const int MaxPrefixLength = 4;

    // Winkler only applied the prefix boost to pairs that were already fairly similar.
    private const double BoostThreshold = 0.7;

    public static double Similarity(string first, string second)
    {
        var jaro = Jaro(first, second);
        if (jaro <= BoostThreshold)
            return jaro;

        var prefixLength = CommonPrefixLength(first, second);
        return jaro + prefixLength * PrefixScale * (1 - jaro);
    }

    public static double Jaro(string first, string second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);

        if (first.Length == 0 && second.Length == 0) return 1.0;
        if (first.Length == 0 || second.Length == 0) return 0.0;

        // Characters only count as matching if they appear within this distance of each other.
        var matchWindow = Math.Max(0, Math.Max(first.Length, second.Length) / 2 - 1);

        var firstMatched = new bool[first.Length];
        var secondMatched = new bool[second.Length];
        var matches = 0;

        for (var i = 0; i < first.Length; i++)
        {
            var start = Math.Max(0, i - matchWindow);
            var end = Math.Min(i + matchWindow + 1, second.Length);

            for (var j = start; j < end; j++)
            {
                if (secondMatched[j] || first[i] != second[j])
                    continue;

                firstMatched[i] = true;
                secondMatched[j] = true;
                matches++;
                break;
            }
        }

        if (matches == 0)
            return 0.0;

        // Walk both sets of matched characters in order; each mismatch is half a transposition.
        var outOfOrder = 0;
        var k = 0;
        for (var i = 0; i < first.Length; i++)
        {
            if (!firstMatched[i])
                continue;

            while (!secondMatched[k])
                k++;

            if (first[i] != second[k])
                outOfOrder++;

            k++;
        }

        double m = matches;
        var transpositions = outOfOrder / 2.0;

        return (m / first.Length + m / second.Length + (m - transpositions) / m) / 3.0;
    }

    private static int CommonPrefixLength(string first, string second)
    {
        var limit = Math.Min(MaxPrefixLength, Math.Min(first.Length, second.Length));
        var length = 0;

        while (length < limit && first[length] == second[length])
            length++;

        return length;
    }
}
