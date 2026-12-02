namespace MediGuard.Domain;

/// <summary>
/// The stored comparison signals for a match. All values are technical text-similarity
/// measures between 0 and 1 (edit distance excepted), never probabilities of error.
/// </summary>
public sealed record SimilaritySignals(
    double Score,
    double OrthographicScore,
    double? PhoneticScore,
    double LevenshteinSimilarity,
    double JaroWinklerSimilarity,
    double BigramSimilarity,
    int EditDistance,
    string FirstSoundKey,
    string SecondSoundKey,
    double? IngredientOverlap,
    bool LooksAlike,
    bool SoundsAlike)
{
    public const int SoundKeyMaxLength = 200;
}
