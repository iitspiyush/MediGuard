using System.Text;

namespace MediGuard.Detection;

/// <summary>
/// Builds a rough sound key for a medicine name so that names spelt differently
/// but likely to sound alike produce the same or similar keys.
/// </summary>
/// <remarks>
/// Soundex and Metaphone were designed for English surnames and discard too much
/// of a short brand name (Soundex keeps four characters). These rules instead keep
/// vowels and target spelling variation common in Indian brand names and Indian
/// English speech: PH/F, soft and hard C, V/W merging, Z heard as J, aspirated
/// consonants (BH, DH, KH...) and EE/OO vowel spellings. They are heuristics chosen
/// for screening, not a validated pronunciation model.
/// </remarks>
public static class PhoneticKey
{
    public static string Encode(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        // Only Latin letters can be mapped; digits and other scripts are ignored.
        var letters = name.ToUpperInvariant().Where(c => c is >= 'A' and <= 'Z').ToArray();
        var key = new StringBuilder(letters.Length);

        for (var i = 0; i < letters.Length; i++)
        {
            var current = letters[i];
            var next = i + 1 < letters.Length ? letters[i + 1] : '\0';
            var consumed = 1;
            string sound;

            switch (current)
            {
                case 'P' when next == 'H':
                    sound = "F";
                    consumed = 2;
                    break;
                case 'S' or 'C' when next == 'H':
                    sound = $"{current}H";
                    consumed = 2;
                    break;
                // Aspirated and unaspirated consonants are easily confused when spoken.
                case 'B' or 'D' or 'G' or 'J' or 'K' or 'T' when next == 'H':
                    sound = current.ToString();
                    consumed = 2;
                    break;
                case 'C' when next == 'K':
                    sound = "K";
                    consumed = 2;
                    break;
                case 'C':
                    sound = next is 'E' or 'I' or 'Y' ? "S" : "K";
                    break;
                case 'E' when next == 'E':
                    sound = "I";
                    consumed = 2;
                    break;
                case 'O' when next == 'O':
                    sound = "U";
                    consumed = 2;
                    break;
                case 'Q':
                    sound = "K";
                    break;
                case 'X':
                    sound = "KS";
                    break;
                case 'Z':
                    sound = "J";
                    break;
                case 'W':
                    sound = "V";
                    break;
                case 'Y':
                    sound = i == 0 && IsVowel(next) ? "Y" : "I";
                    break;
                case 'H':
                    // Pronounced at the start of a name, largely silent elsewhere.
                    sound = i == 0 ? "H" : "";
                    break;
                default:
                    sound = current.ToString();
                    break;
            }

            AppendCollapsingRepeats(key, sound);
            i += consumed - 1;
        }

        return key.ToString();
    }

    // Doubled letters ("LL", "TT") are not heard as two sounds.
    private static void AppendCollapsingRepeats(StringBuilder key, string sound)
    {
        foreach (var c in sound)
        {
            if (key.Length == 0 || key[^1] != c)
                key.Append(c);
        }
    }

    private static bool IsVowel(char c) => c is 'A' or 'E' or 'I' or 'O' or 'U';
}
