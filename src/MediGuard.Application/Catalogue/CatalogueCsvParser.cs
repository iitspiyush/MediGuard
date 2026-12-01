using System.Text;
using System.Text.RegularExpressions;
using MediGuard.Domain;

namespace MediGuard.Application.Catalogue;

public sealed record CatalogueRow(int LineNumber, string BrandName, string? DosageForm, string? Manufacturer, IReadOnlyList<Composition.Line> Ingredients);

public sealed record CatalogueParseResult(IReadOnlyList<CatalogueRow> Rows, IReadOnlyList<string> Problems);

/// <summary>
/// Reads a medicine catalogue CSV with the columns BrandName, Ingredients and optionally
/// DosageForm and Manufacturer. Ingredients are separated by "+" or ";", each optionally
/// followed by a strength: "Amoxicillin 500 mg + Clavulanic Acid 125 mg".
/// </summary>
public static partial class CatalogueCsvParser
{
    public const int MaxRows = 5000;

    public static async Task<CatalogueParseResult> ParseAsync(TextReader reader, CancellationToken cancellationToken = default)
    {
        var rows = new List<CatalogueRow>();
        var problems = new List<string>();

        var headerLine = await reader.ReadLineAsync(cancellationToken);
        if (headerLine is null)
            return new CatalogueParseResult(rows, ["The file is empty."]);

        var header = SplitLine(headerLine)?.Select(h => h.Trim()).ToList() ?? [];
        var brandColumn = header.FindIndex(h => h.Equals("BrandName", StringComparison.OrdinalIgnoreCase));
        var ingredientsColumn = header.FindIndex(h => h.Equals("Ingredients", StringComparison.OrdinalIgnoreCase));
        var formColumn = header.FindIndex(h => h.Equals("DosageForm", StringComparison.OrdinalIgnoreCase));
        var manufacturerColumn = header.FindIndex(h => h.Equals("Manufacturer", StringComparison.OrdinalIgnoreCase));

        if (brandColumn < 0 || ingredientsColumn < 0)
            return new CatalogueParseResult(rows, ["The header must include BrandName and Ingredients columns."]);

        var lineNumber = 1;
        while (await reader.ReadLineAsync(cancellationToken) is { } line)
        {
            lineNumber++;
            if (string.IsNullOrWhiteSpace(line))
                continue;

            if (rows.Count + problems.Count >= MaxRows)
            {
                problems.Add($"Only the first {MaxRows} rows were read; split larger files into several imports.");
                break;
            }

            var fields = SplitLine(line);
            if (fields is null)
            {
                problems.Add($"Line {lineNumber}: unterminated quoted field (values cannot span lines).");
                continue;
            }

            var brandName = Field(fields, brandColumn);
            var ingredients = ParseIngredients(Field(fields, ingredientsColumn));
            var error = Validate(brandName, ingredients, Field(fields, formColumn), Field(fields, manufacturerColumn));

            if (error is not null)
                problems.Add($"Line {lineNumber}: {error}");
            else
                rows.Add(new CatalogueRow(lineNumber, brandName!, Field(fields, formColumn), Field(fields, manufacturerColumn), ingredients));
        }

        return new CatalogueParseResult(rows, problems);
    }

    public static IReadOnlyList<Composition.Line> ParseIngredients(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return [];

        return text
            .Split(['+', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(part =>
            {
                var match = TrailingStrength().Match(part);
                return match.Success && match.Index > 0
                    ? new Composition.Line(part[..match.Index].Trim(), match.Value.Trim())
                    : new Composition.Line(part, null);
            })
            .ToList();
    }

    private static string? Validate(string? brandName, IReadOnlyList<Composition.Line> ingredients, string? dosageForm, string? manufacturer)
    {
        if (brandName is null)
            return "BrandName is empty.";
        if (brandName.Length > Medicine.BrandNameMaxLength)
            return $"BrandName is longer than {Medicine.BrandNameMaxLength} characters.";
        if (ingredients.Count == 0)
            return $"{brandName} has no ingredients.";
        if (ingredients.Any(i => i.Name.Length > Ingredient.NameMaxLength || i.Strength?.Length > Medicine.StrengthMaxLength))
            return $"{brandName} has an ingredient or strength that is too long.";
        if (ingredients.Select(i => i.Name.ToUpperInvariant()).Distinct().Count() != ingredients.Count)
            return $"{brandName} lists the same ingredient twice.";
        if (dosageForm?.Length > Medicine.DosageFormMaxLength || manufacturer?.Length > Medicine.ManufacturerMaxLength)
            return $"{brandName} has a dosage form or manufacturer that is too long.";
        return null;
    }

    private static string? Field(IReadOnlyList<string> fields, int index) =>
        index >= 0 && index < fields.Count && !string.IsNullOrWhiteSpace(fields[index]) ? fields[index].Trim() : null;

    /// <summary>Splits one CSV line, honouring double-quoted fields and "" escapes. Null if a quote is left open.</summary>
    private static List<string>? SplitLine(string line)
    {
        var fields = new List<string>();
        var current = new StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (inQuotes)
            {
                if (c == '"' && i + 1 < line.Length && line[i + 1] == '"')
                {
                    current.Append('"');
                    i++;
                }
                else if (c == '"')
                {
                    inQuotes = false;
                }
                else
                {
                    current.Append(c);
                }
            }
            else if (c == '"')
            {
                inQuotes = true;
            }
            else if (c == ',')
            {
                fields.Add(current.ToString());
                current.Clear();
            }
            else
            {
                current.Append(c);
            }
        }

        if (inQuotes)
            return null;

        fields.Add(current.ToString());
        return fields;
    }

    [GeneratedRegex(@"\d+(?:\.\d+)?\s*(?:mcg|µg|mg|gm|g|ml|iu|%)(?:\s*/\s*\d*(?:\.\d+)?\s*(?:mcg|mg|g|ml))?(?:\s*[wv]/[wv])?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TrailingStrength();
}
