using System.Globalization;
using System.Text.RegularExpressions;

namespace MediGuard.Detection;

/// <summary>
/// How two medicines relate beyond their names. Null means the information was
/// missing for at least one of them, which is different from "not the same".
/// </summary>
public sealed record ContextComparison(
    IReadOnlyList<string> SharedIngredients,
    IReadOnlyList<string> FirstOnlyIngredients,
    IReadOnlyList<string> SecondOnlyIngredients,
    double? IngredientOverlap,
    bool? SameDosageForm,
    bool? SameStrength);

public static partial class ContextComparer
{
    public static ContextComparison Compare(MedicineProfile first, MedicineProfile second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);

        var firstIngredients = NormalizeIngredients(first.Ingredients);
        var secondIngredients = NormalizeIngredients(second.Ingredients);

        var shared = firstIngredients.Intersect(secondIngredients).Order().ToList();

        // Jaccard overlap: shared ingredients over all distinct ingredients of both.
        double? overlap = firstIngredients.Count > 0 && secondIngredients.Count > 0
            ? (double)shared.Count / firstIngredients.Union(secondIngredients).Count()
            : null;

        return new ContextComparison(
            shared,
            firstIngredients.Except(secondIngredients).Order().ToList(),
            secondIngredients.Except(firstIngredients).Order().ToList(),
            overlap,
            CompareWhenBothKnown(first.DosageForm, second.DosageForm, DosageForms.Canonicalize),
            CompareWhenBothKnown(first.Strength, second.Strength, CompactStrength));
    }

    private static HashSet<string> NormalizeIngredients(IEnumerable<string> ingredients) =>
        ingredients
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => string.Join(' ', name.Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant())
            .ToHashSet();

    private static bool? CompareWhenBothKnown(string? first, string? second, Func<string, string> canonicalize)
    {
        if (string.IsNullOrWhiteSpace(first) || string.IsNullOrWhiteSpace(second))
            return null;

        return canonicalize(first) == canonicalize(second);
    }

    // "650 mg", "650MG" and "0.65 g" describe the same strength: masses are converted
    // to milligrams, other units (ml, IU, %) are compared as written.
    private static string CompactStrength(string strength)
    {
        var inMilligrams = MassPattern().Replace(strength, match =>
        {
            var value = decimal.Parse(match.Groups["value"].Value, CultureInfo.InvariantCulture);
            var factor = match.Groups["unit"].Value.ToUpperInvariant() switch
            {
                "G" or "GM" => 1000m,
                "MCG" or "UG" or "µG" => 0.001m,
                _ => 1m
            };
            return (value * factor).ToString("0.######", CultureInfo.InvariantCulture) + "MG";
        });
        return string.Concat(inMilligrams.Where(c => !char.IsWhiteSpace(c))).ToUpperInvariant();
    }

    [GeneratedRegex(@"(?<value>\d+(?:\.\d+)?)\s*(?<unit>mcg|µg|ug|mg|gm|g)(?![a-z])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MassPattern();
}
