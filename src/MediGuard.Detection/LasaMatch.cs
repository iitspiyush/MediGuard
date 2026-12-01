namespace MediGuard.Detection;

[Flags]
public enum MatchBasis
{
    None = 0,
    LookAlike = 1,
    SoundAlike = 2
}

/// <summary>
/// An explained match between two medicines. <see cref="Score"/> is a ranking value
/// derived from the text signals (see <see cref="LasaDetector"/>); it orders candidates
/// for human review and is not a probability of a medication error.
/// </summary>
public sealed record LasaMatch(
    NameComparison Name,
    ContextComparison Context,
    double OrthographicScore,
    double? PhoneticScore,
    double Score,
    MatchBasis Basis,
    IReadOnlyList<string> Reasons);

/// <summary>An existing medicine that resembles a name being screened.</summary>
public sealed record CandidateMatch(int MedicineId, LasaMatch Match);

/// <summary>Two medicines within one catalogue that resemble each other.</summary>
public sealed record CandidatePair(int FirstMedicineId, int SecondMedicineId, LasaMatch Match);
