namespace MediGuard.Detection;

/// <summary>
/// Normalizes two medicine names and measures how alike they look and sound.
/// </summary>
public static class NameComparer
{
    public static NameComparison Compare(string first, string second)
    {
        var firstName = NormalizeOrThrow(first, nameof(first));
        var secondName = NormalizeOrThrow(second, nameof(second));

        // Spacing and hyphenation are neither seen nor heard reliably ("Pan-D" vs "PanD"),
        // so character-level signals compare the names with spaces removed.
        var firstCompact = firstName.Replace(" ", "");
        var secondCompact = secondName.Replace(" ", "");

        var firstKey = PhoneticKey.Encode(firstCompact);
        var secondKey = PhoneticKey.Encode(secondCompact);

        double? phoneticSimilarity = firstKey.Length > 0 && secondKey.Length > 0
            ? Levenshtein.Similarity(firstKey, secondKey)
            : null;

        return new NameComparison(
            firstName,
            secondName,
            Levenshtein.Distance(firstCompact, secondCompact),
            Levenshtein.Similarity(firstCompact, secondCompact),
            JaroWinkler.Similarity(firstCompact, secondCompact),
            CharacterNGrams.DiceSimilarity(firstCompact, secondCompact),
            firstKey,
            secondKey,
            phoneticSimilarity);
    }

    private static string NormalizeOrThrow(string name, string parameterName)
    {
        ArgumentNullException.ThrowIfNull(name, parameterName);

        var normalized = NameNormalizer.Normalize(name);
        if (normalized.Length == 0)
            throw new ArgumentException($"'{name}' does not contain a medicine name to compare.", parameterName);

        return normalized;
    }
}
