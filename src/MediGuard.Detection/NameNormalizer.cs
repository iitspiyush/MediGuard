using System.Text.RegularExpressions;

namespace MediGuard.Detection;

/// <summary>
/// Reduces a medicine name as it appears on a label, prescription or catalogue
/// line to the brand stem used for comparison, e.g. "Dolo-650 Tablet" becomes "DOLO".
/// </summary>
public static partial class NameNormalizer
{
    // Words that describe the dosage form rather than the brand. Release and
    // combination modifiers (SR, XR, MR, DUO, FORTE, D...) are deliberately kept:
    // "Glycomet" and "Glycomet SR" are different products and must stay distinguishable.
    private static readonly HashSet<string> DosageFormWords =
    [
        "TAB", "TABS", "TABLET", "TABLETS",
        "CAP", "CAPS", "CAPSULE", "CAPSULES",
        "SYP", "SYRUP", "SUSP", "SUSPENSION",
        "INJ", "INJECTION", "SOLN", "SOLUTION",
        "DROP", "DROPS", "CREAM", "GEL", "OINT", "OINTMENT", "LOTION",
        "SPRAY", "INHALER", "SACHET", "POWDER"
    ];

    public static string Normalize(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        var withoutStrength = StrengthPattern().Replace(name, " ");

        // Bare numbers are dropped too: Indian brands often carry the strength
        // without a unit ("Dolo-650", "Telma 40"). Mixed tokens such as "D3" stay.
        var tokens = NonAlphanumeric()
            .Split(withoutStrength.ToUpperInvariant())
            .Where(token => token.Length > 0 && !token.All(char.IsAsciiDigit))
            .ToList();

        var brandTokens = tokens.Where(token => !DosageFormWords.Contains(token)).ToList();

        // A name made only of form words is still a name; keep it rather than return nothing.
        return string.Join(' ', brandTokens.Count > 0 ? brandTokens : tokens);
    }

    // Matches strengths such as "500mg", "2.5 MG", "5mg/5ml", "200 ml", "60000 IU" and "5% w/v".
    // The lookarounds stop it from eating digits inside a word ("D3") or the
    // start of a following word ("650 Gel" must not lose the G).
    [GeneratedRegex(
        @"(?<![a-z\d])\d+(?:\.\d+)?\s*(?:mcg|µg|ug|mg|gm|g|ml|iu|%)" +
        @"(?:\s*/\s*(?:\d+(?:\.\d+)?\s*)?(?:mcg|mg|gm|g|ml))?" +
        @"(?:\s*[wv]\s*/\s*[wv])?(?![a-z])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex StrengthPattern();

    // Combining marks (\p{M}) are kept so names in scripts such as Devanagari are not split apart.
    [GeneratedRegex(@"[^\p{L}\p{M}\p{N}]+")]
    private static partial Regex NonAlphanumeric();
}
