namespace MediGuard.Detection;

/// <summary>
/// Edit distance: the minimum number of single-character insertions, deletions
/// and substitutions needed to turn one string into the other.
/// </summary>
public static class Levenshtein
{
    public static int Distance(string source, string target)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(target);

        if (source.Length == 0) return target.Length;
        if (target.Length == 0) return source.Length;

        // Only the previous row of the DP matrix is needed to compute the next one,
        // so two rows are kept instead of the full source x target table.
        var previous = new int[target.Length + 1];
        var current = new int[target.Length + 1];

        for (var j = 0; j <= target.Length; j++)
            previous[j] = j;

        for (var i = 1; i <= source.Length; i++)
        {
            current[0] = i;

            for (var j = 1; j <= target.Length; j++)
            {
                var substitutionCost = source[i - 1] == target[j - 1] ? 0 : 1;

                current[j] = Math.Min(
                    Math.Min(current[j - 1] + 1, previous[j] + 1),
                    previous[j - 1] + substitutionCost);
            }

            (previous, current) = (current, previous);
        }

        return previous[target.Length];
    }

    /// <summary>
    /// Distance scaled by the longer string's length and inverted, giving a value
    /// from 0 (nothing in common) to 1 (identical).
    /// </summary>
    public static double Similarity(string source, string target)
    {
        var distance = Distance(source, target);
        var longerLength = Math.Max(source.Length, target.Length);

        return longerLength == 0 ? 1.0 : 1.0 - (double)distance / longerLength;
    }
}
