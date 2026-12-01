using System.Globalization;

namespace MediGuard.Application;

internal static class IngredientNames
{
    /// <summary>
    /// One spelling per ingredient ("PARACETAMOL", " paracetamol" → "Paracetamol") so the
    /// unique ingredient list does not fill with case variants.
    /// </summary>
    public static string Canonicalize(string name)
    {
        var collapsed = string.Join(' ', name.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        return CultureInfo.InvariantCulture.TextInfo.ToTitleCase(collapsed.ToLowerInvariant());
    }
}
