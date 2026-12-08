using System.Text.RegularExpressions;

namespace MediGuard.Detection;

///
public static partial class NameNormalizer
{
    public static string Normalize(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        var withoutStrength = StrengthPattern().Replace(name, " ");


        var tokens = NonAlphanumeric()
            .Split(withoutStrength.ToUpperInvariant())
            .Where(token => token.Length > 0 && !token.All(char.IsAsciiDigit))
            .ToList();


        var brandTokens = tokens.Where(token => !DosageForms.IsFormWord(token)).ToList();

        return string.Join(' ', brandTokens.Count > 0 ? brandTokens : tokens);
    }


    [GeneratedRegex(
        @"(?<![a-z\d])\d+(?:\.\d+)?\s*(?:mcg|µg|ug|mg|gm|g|ml|iu|%)" +
        @"(?:\s*/\s*(?:\d+(?:\.\d+)?\s*)?(?:mcg|mg|gm|g|ml))?" +
        @"(?:\s*[wv]\s*/\s*[wv])?(?![a-z])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex StrengthPattern();

    [GeneratedRegex(@"[^\p{L}\p{M}\p{N}]+")]
    private static partial Regex NonAlphanumeric();
}
