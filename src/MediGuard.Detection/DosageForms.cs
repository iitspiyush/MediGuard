namespace MediGuard.Detection;

/// <summary>
/// Dosage-form vocabulary shared by name normalization (which strips these words)
/// and context comparison (which needs "Tab" and "Tablet" to be treated as equal).
/// </summary>
internal static class DosageForms
{
    private static readonly Dictionary<string, string> CanonicalByWord = new(StringComparer.OrdinalIgnoreCase)
    {
        ["TAB"] = "TABLET", ["TABS"] = "TABLET", ["TABLET"] = "TABLET", ["TABLETS"] = "TABLET",
        ["CAP"] = "CAPSULE", ["CAPS"] = "CAPSULE", ["CAPSULE"] = "CAPSULE", ["CAPSULES"] = "CAPSULE",
        ["SYP"] = "SYRUP", ["SYRUP"] = "SYRUP",
        ["SUSP"] = "SUSPENSION", ["SUSPENSION"] = "SUSPENSION",
        ["INJ"] = "INJECTION", ["INJECTION"] = "INJECTION",
        ["SOLN"] = "SOLUTION", ["SOLUTION"] = "SOLUTION",
        ["DROP"] = "DROPS", ["DROPS"] = "DROPS",
        ["OINT"] = "OINTMENT", ["OINTMENT"] = "OINTMENT",
        ["CREAM"] = "CREAM", ["GEL"] = "GEL", ["LOTION"] = "LOTION", ["SPRAY"] = "SPRAY",
        ["INHALER"] = "INHALER", ["SACHET"] = "SACHET", ["POWDER"] = "POWDER"
    };

    public static bool IsFormWord(string word) => CanonicalByWord.ContainsKey(word);

    /// <summary>Returns the canonical form, or the trimmed upper-case input if it is not a known word.</summary>
    public static string Canonicalize(string dosageForm)
    {
        var trimmed = dosageForm.Trim().TrimEnd('.');
        return CanonicalByWord.TryGetValue(trimmed, out var canonical) ? canonical : trimmed.ToUpperInvariant();
    }
}
