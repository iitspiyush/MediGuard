using System.Globalization;

namespace MediGuard.Application;

internal static class IngredientNames
{
    public static string Canonicalize(string name)
    {
        var collapsed = string.Join(' ', name.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        return CultureInfo.InvariantCulture.TextInfo.ToTitleCase(collapsed.ToLowerInvariant());
    }
}
