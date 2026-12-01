namespace MediGuard.Detection;

/// <summary>
/// Turns the numeric signals for a match into plain-language reasons a pharmacist
/// or regulatory reviewer can check against the names themselves.
/// </summary>
internal static class MatchExplainer
{
    private const int MinimumAffixLength = 3;

    public static IReadOnlyList<string> Explain(
        NameComparison name,
        ContextComparison context,
        MatchBasis basis,
        MedicineProfile first,
        MedicineProfile second)
    {
        var reasons = new List<string>();
        var firstCompact = name.FirstName.Replace(" ", "");
        var secondCompact = name.SecondName.Replace(" ", "");

        if (firstCompact == secondCompact)
        {
            reasons.Add($"The names are identical once strength and dosage form are removed ({name.FirstName}).");
        }
        else
        {
            if (basis.HasFlag(MatchBasis.LookAlike))
                reasons.Add($"Similar spelling: {name.EditDistance} character edit(s) apart.");

            var prefix = CommonPrefix(firstCompact, secondCompact);
            if (prefix.Length >= MinimumAffixLength)
                reasons.Add($"Both names begin with \"{prefix}\".");

            var suffix = CommonSuffix(firstCompact, secondCompact);
            if (suffix.Length >= MinimumAffixLength)
                reasons.Add($"Both names end with \"{suffix}\".");

            if (basis.HasFlag(MatchBasis.SoundAlike))
            {
                reasons.Add(name.FirstPhoneticKey == name.SecondPhoneticKey
                    ? $"Both names have the same sound key ({name.FirstPhoneticKey})."
                    : $"Similar sound keys ({name.FirstPhoneticKey} / {name.SecondPhoneticKey}).");
            }
        }

        AddIngredientReason(reasons, context, first, second);

        if (context.SameDosageForm == false)
            reasons.Add($"Different dosage forms ({first.DosageForm} vs {second.DosageForm}).");

        return reasons;
    }

    private static void AddIngredientReason(List<string> reasons, ContextComparison context, MedicineProfile first, MedicineProfile second)
    {
        switch (context.IngredientOverlap)
        {
            case null:
                reasons.Add("Ingredient information is missing for at least one medicine.");
                break;
            case 0:
                reasons.Add("No active ingredients in common, so a mix-up would mean receiving a different medicine.");
                break;
            case 1:
                reasons.Add($"Same active ingredients ({string.Join(", ", context.SharedIngredients)}).");
                if (context.SameStrength == false)
                    reasons.Add($"Different strengths ({first.Strength} vs {second.Strength}).");
                break;
            default:
                reasons.Add($"Partly the same ingredients: shares {string.Join(", ", context.SharedIngredients)}; " +
                            $"differs in {string.Join(", ", context.FirstOnlyIngredients.Concat(context.SecondOnlyIngredients))}.");
                break;
        }
    }

    private static string CommonPrefix(string first, string second)
    {
        var length = 0;
        while (length < first.Length && length < second.Length && first[length] == second[length])
            length++;
        return first[..length];
    }

    private static string CommonSuffix(string first, string second)
    {
        var length = 0;
        while (length < first.Length && length < second.Length
               && first[^(length + 1)] == second[^(length + 1)])
            length++;
        return first[^length..];
    }
}
