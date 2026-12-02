namespace MediGuard.Detection;

/// <summary>
/// Normalizes two medicine names and measures how alike they look and sound.
/// </summary>
public static class NameComparer
{
    public static NameComparison Compare(string first, string second)
    {
        return Compare(PrepareOrThrow(first, nameof(first)), PrepareOrThrow(second, nameof(second)));
    }

    internal static NameComparison Compare(PreparedName first, PreparedName second)
    {
        double? phoneticSimilarity = first.SoundKey.Length > 0 && second.SoundKey.Length > 0
            ? Levenshtein.Similarity(first.SoundKey, second.SoundKey)
            : null;

        return new NameComparison(
            first.Normalized,
            second.Normalized,
            Levenshtein.Distance(first.Compact, second.Compact),
            Levenshtein.Similarity(first.Compact, second.Compact),
            JaroWinkler.Similarity(first.Compact, second.Compact),
            CharacterNGrams.DiceSimilarity(first.Compact, second.Compact),
            first.SoundKey,
            second.SoundKey,
            phoneticSimilarity);
    }

    private static PreparedName PrepareOrThrow(string name, string parameterName)
    {
        ArgumentNullException.ThrowIfNull(name, parameterName);

        return PreparedName.Create(name)
            ?? throw new ArgumentException($"'{name}' does not contain a medicine name to compare.", parameterName);
    }
}

/// <summary>
/// A name normalized once and reused, so catalogue-wide comparisons do not repeat
/// the regex and phonetic work for every pair.
/// </summary>
internal sealed record PreparedName(string Normalized, string Compact, string SoundKey)
{
    public static PreparedName? Create(string name)
    {
        var normalized = NameNormalizer.Normalize(name);
        if (normalized.Length == 0)
            return null;

        // Spacing and hyphenation are not seen reliably ("Pan-D" vs "PanD"), so spelling
        // signals compare the names with spaces removed. The sound key keeps the words,
        // because a single-letter word is spoken as its letter name.
        var compact = normalized.Replace(" ", "");
        return new PreparedName(normalized, compact, PhoneticKey.Encode(normalized));
    }
}
