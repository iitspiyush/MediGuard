namespace MediGuard.Detection;

/// <summary>
/// The individual similarity signals for one pair of medicine names, kept separate
/// so a report can show why a pair was flagged. Every value is a technical text
/// comparison from 0 to 1, not a probability of a medication error.
/// </summary>
public sealed record NameComparison(
    string FirstName,
    string SecondName,
    int EditDistance,
    double LevenshteinSimilarity,
    double JaroWinklerSimilarity,
    double BigramSimilarity,
    string FirstPhoneticKey,
    string SecondPhoneticKey,
    // Null when either name has no Latin letters to build a sound key from.
    double? PhoneticSimilarity);
