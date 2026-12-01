namespace MediGuard.Detection;

/// <summary>
/// What the detection engine needs to know about one medicine. Kept independent
/// of the database entities so the engine can be used and tested on its own.
/// </summary>
public sealed record MedicineProfile(
    string Name,
    IReadOnlyCollection<string> Ingredients,
    string? DosageForm = null,
    string? Strength = null);

/// <summary>A medicine from a catalogue, identified so results can be traced back to it.</summary>
public sealed record CatalogueEntry(int MedicineId, MedicineProfile Profile);
