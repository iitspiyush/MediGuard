namespace MediGuard.Detection;

[Flags]
public enum MatchBasis
{
    None = 0,
    LookAlike = 1,
    SoundAlike = 2
}

public sealed record LasaMatch(
    NameComparison Name,
    ContextComparison Context,
    double OrthographicScore,
    double? PhoneticScore,
    double Score,
    MatchBasis Basis,
    IReadOnlyList<string> Reasons);

public sealed record CandidateMatch(int MedicineId, LasaMatch Match);

/// <summary>Two medicines within one catalogue that resemble each other.</summary>
public sealed record CandidatePair(int FirstMedicineId, int SecondMedicineId, LasaMatch Match);
