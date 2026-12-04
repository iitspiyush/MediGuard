using System.Text;
using System.Text.RegularExpressions;

namespace MediGuard.Application.Catalogue.Nrces;

/// <summary>One active ingredient of an NRCeS product, with its SNOMED CT substance identifier.</summary>
public sealed record NrcesIngredient(string SubstanceCode, string Name, string? Strength);

/// <summary>
/// One NRCeS brand record mapped to MediGuard's reference catalogue. <see cref="BrandName"/> is the
/// product name ("Pantocid"), which is what the detection engine compares; <see cref="Description"/>
/// is the source's full text ("Pantocid 40 mg/vial powder for solution for injection").
/// </summary>
public sealed record NrcesMedicine(
    string BrandCode, string Description, string BrandName, string? DosageForm, string? Manufacturer, IReadOnlyList<NrcesIngredient> Ingredients);

public sealed record NrcesPackage(IReadOnlyList<NrcesMedicine> Medicines, int BrandRows, int RejectedRows, IReadOnlyList<string> Problems);

/// <summary>
/// Reads the NRCeS "Common Drug Codes for India" flat-file package (tab-separated files with a
/// header row) and maps each brand to a reference medicine. Brands link to ProductMaster (the brand
/// name), SupplierMaster (the manufacturer) and GenericMaster, which links to SubstanceMaster
/// (ingredients, "+"-separated) and DrugFormMaster (the dose form). Clinical text, routes and
/// chemistry columns are not read: name screening does not need them.
/// </summary>
public static partial class NrcesPackageReader
{
    public const string SourceName = "NRCeS Common Drug Codes for India (C-DAC Pune), CC BY 4.0";

    private const int ExamplesPerProblem = 10;

    public static NrcesPackage Read(string folder)
    {
        if (!Directory.Exists(folder))
            throw new RequestValidationException($"The folder {folder} does not exist.");

        var products = ReadMaster(folder, "ProductMaster.txt", "Identifier", "Product Name");
        var suppliers = ReadMaster(folder, "SupplierMaster.txt", "Identifier", "Supplier Name");
        var substances = ReadMaster(folder, "SubstanceMaster.txt", "Identifier", "Substance Name");
        var forms = ReadMaster(folder, "DrugFormMaster.txt", "Id", "Dose Form");
        var generics = ReadTable(folder, "GenericMaster.txt", "Identifier", "Generic Name", "Substance Identifier", "Dose Form")
            .GroupBy(r => r[0]).ToDictionary(g => g.Key, g => g.First());
        var brands = ReadTable(folder, "BrandMaster.txt", "Identifier", "Brand Name", "Product Identifier", "Supplier Identifier", "Generic Identifier");

        // Longest first, so "prolonged-release oral tablet" wins over "oral tablet".
        var formPhrases = forms.Values.Distinct(StringComparer.OrdinalIgnoreCase).OrderByDescending(f => f.Length).ToList();

        var problems = new ProblemLog();
        var medicines = new List<NrcesMedicine>(brands.Count);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var rejected = 0;

        foreach (var row in brands)
        {
            var (code, description, productCode, supplierCode, genericCode) = (row[0], row[1], row[2], row[3], row[4]);

            if (code.Length == 0 || description.Length == 0)
            {
                problems.Add("Brand rows without an identifier or name were skipped", $"line {row.LineNumber}");
                rejected++;
                continue;
            }
            if (!seen.Add(code))
            {
                problems.Add("Repeated brand identifiers were skipped after the first", code);
                rejected++;
                continue;
            }

            var formPhrase = formPhrases.FirstOrDefault(f => description.EndsWith(" " + f, StringComparison.OrdinalIgnoreCase));

            string brandName;
            if (products.TryGetValue(productCode, out var productName))
            {
                brandName = productName;
            }
            else
            {
                problems.Add("Brands whose product is missing use their own name without the dose form", $"{code} {description}");
                brandName = formPhrase is null ? description : description[..^(formPhrase.Length + 1)];
            }

            string? manufacturer = null;
            if (supplierCode.Length > 0 && !suppliers.TryGetValue(supplierCode, out manufacturer))
                problems.Add("Brands whose supplier is missing have no manufacturer", $"{code} {description}");

            string? dosageForm = null;
            var ingredients = new List<NrcesIngredient>();
            if (genericCode.Length == 0)
            {
                problems.Add("Brands without a generic have no ingredients", $"{code} {description}");
            }
            else if (!generics.TryGetValue(genericCode, out var generic))
            {
                problems.Add("Brands whose generic is missing from GenericMaster have no ingredients", $"{code} {description} (generic {genericCode})");
            }
            else
            {
                if (!forms.TryGetValue(generic[3], out dosageForm))
                    problems.Add("Generics whose dose form is missing were loaded without one", genericCode);
                else if (formPhrase is not null && !formPhrase.Equals(dosageForm, StringComparison.OrdinalIgnoreCase))
                    problems.Add("Brand names stating a different form from their generic use the generic's coded form", $"{code} {description} → {dosageForm}");

                var substanceCodes = generic[2].Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct().ToList();
                foreach (var substanceCode in substanceCodes)
                {
                    if (!substances.TryGetValue(substanceCode, out var substance))
                    {
                        problems.Add("Ingredients missing from SubstanceMaster were left out", $"{code} {description} (substance {substanceCode})");
                        continue;
                    }

                    var strength = StrengthIn(generic[1], substance)
                        ?? (substanceCodes.Count == 1 ? StrengthFromDescription(description, brandName, formPhrase) : null);
                    if (strength is null)
                        problems.Add("Ingredient strengths that could not be read were left empty", $"{code} {description}: {substance}");

                    ingredients.Add(new NrcesIngredient(substanceCode, substance, strength));
                }
            }

            dosageForm ??= formPhrase is null ? null : forms.Values.First(f => f.Equals(formPhrase, StringComparison.OrdinalIgnoreCase));

            if (Too(brandName, MediGuard.Domain.Medicine.BrandNameMaxLength) || Too(description, MediGuard.Domain.Medicine.SourceDescriptionMaxLength)
                || Too(dosageForm, MediGuard.Domain.Medicine.DosageFormMaxLength) || Too(manufacturer, MediGuard.Domain.Medicine.ManufacturerMaxLength)
                || ingredients.Any(i => Too(i.Name, MediGuard.Domain.Ingredient.NameMaxLength) || Too(i.Strength, MediGuard.Domain.Medicine.StrengthMaxLength)))
            {
                problems.Add("Brands with a value longer than MediGuard stores were skipped", $"{code} {description}");
                rejected++;
                continue;
            }

            medicines.Add(new NrcesMedicine(code, description, brandName, dosageForm, manufacturer, ingredients));
        }

        return new NrcesPackage(medicines, brands.Count, rejected, problems.Summarise());
    }

    /// <summary>
    /// The strength written after an ingredient in a generic name, e.g. "Aceclofenac 100 mg and
    /// acetaminophen 325 mg oral tablet" gives "325 mg" for Acetaminophen. Salt names are often
    /// written in brackets after the base name ("Piperacillin (as piperacillin sodium) 3 g").
    /// </summary>
    internal static string? StrengthIn(string genericName, string substance)
    {
        // A name can appear more than once ("Ceftazidime anhydrous (as ceftazidime) 1 g"); the
        // first mention followed by a strength wins.
        foreach (var name in new[] { substance, substance.Split(' ')[0] }.Distinct())
        {
            foreach (var at in WordIndexes(genericName, name))
            {
                var match = StrengthAfterName().Match(genericName, at + name.Length);
                if (match.Success)
                    return Collapse(match.Groups["strength"].Value);
            }
        }
        return null;
    }

    /// <summary>For one-ingredient products: the text between the product name and the dose form, e.g. "40 mg/vial".</summary>
    private static string? StrengthFromDescription(string description, string brandName, string? formPhrase)
    {
        var body = formPhrase is null ? description : description[..^(formPhrase.Length + 1)];
        if (!body.StartsWith(brandName, StringComparison.OrdinalIgnoreCase))
            return null;

        var strength = Collapse(body[brandName.Length..]);
        return strength.Length > 0 && char.IsAsciiDigit(strength[0]) ? strength : null;
    }

    private static IEnumerable<int> WordIndexes(string text, string word)
    {
        for (var at = text.IndexOf(word, StringComparison.OrdinalIgnoreCase); at >= 0; at = text.IndexOf(word, at + 1, StringComparison.OrdinalIgnoreCase))
        {
            var startsWord = at == 0 || !char.IsLetterOrDigit(text[at - 1]);
            var end = at + word.Length;
            var endsWord = end == text.Length || !char.IsLetterOrDigit(text[end]);
            if (startsWord && endsWord)
                yield return at;
        }
    }

    private static bool Too(string? value, int maxLength) => value?.Length > maxLength;

    private static string Collapse(string value) =>
        string.Join(' ', value.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

    private static Dictionary<string, string> ReadMaster(string folder, string fileName, string idColumn, string nameColumn)
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var row in ReadTable(folder, fileName, idColumn, nameColumn))
        {
            if (row[0].Length > 0 && row[1].Length > 0)
                map.TryAdd(row[0], Collapse(row[1]));
        }
        return map;
    }

    private sealed record Row(int LineNumber, string[] Values)
    {
        public string this[int index] => Values[index];
    }

    /// <summary>
    /// Reads the named columns of a tab-separated file. Rows may have trailing tabs or be short
    /// (missing trailing fields read as empty); line endings may be LF or CRLF.
    /// </summary>
    private static List<Row> ReadTable(string folder, string fileName, params string[] columns)
    {
        var path = Path.Combine(folder, fileName);
        if (!File.Exists(path))
            throw new RequestValidationException($"{fileName} is missing from {folder}.");

        using var reader = new StreamReader(path, new UTF8Encoding(false, throwOnInvalidBytes: true), detectEncodingFromByteOrderMarks: true);
        var header = (reader.ReadLine() ?? "").Split('\t').Select(h => h.Trim()).ToList();
        var indexes = columns.Select(c => header.FindIndex(h => h.Equals(c, StringComparison.OrdinalIgnoreCase))).ToArray();
        var missing = columns.Where((_, i) => indexes[i] < 0).ToList();
        if (missing.Count > 0)
            throw new RequestValidationException($"{fileName} has no {string.Join(", ", missing)} column.");

        var rows = new List<Row>();
        var lineNumber = 1;
        while (reader.ReadLine() is { } line)
        {
            lineNumber++;
            if (string.IsNullOrWhiteSpace(line))
                continue;

            var fields = line.Split('\t');
            rows.Add(new Row(lineNumber, indexes.Select(i => i < fields.Length ? fields[i].Trim() : "").ToArray()));
        }
        return rows;
    }

    /// <summary>Groups problems by kind with a count and a few examples, so a 94,000-row import stays readable.</summary>
    private sealed class ProblemLog
    {
        private readonly Dictionary<string, (int Count, List<string> Examples)> _byKind = [];

        public void Add(string kind, string example)
        {
            if (!_byKind.TryGetValue(kind, out var entry))
                entry = (0, []);
            if (entry.Examples.Count < ExamplesPerProblem)
                entry.Examples.Add(example);
            _byKind[kind] = (entry.Count + 1, entry.Examples);
        }

        public IReadOnlyList<string> Summarise() =>
            _byKind.Select(p => $"{p.Key}: {p.Value.Count:N0}. Examples: {string.Join("; ", p.Value.Examples)}").ToList();
    }

    [GeneratedRegex(
        @"\G[\s)]*(?:\([^)]*\)\s*)?(?<strength>\d[\d,]*(?:\.\d+)?\s*(?:million\s+)?" +
        @"(?:mg|g|kg|micrograms?|mcg|µg|nanograms?|ng|units?|iu|international\s+units?|ml|l|mmol|meq|%)(?![a-z])" +
        @"(?:\s*/\s*(?:\d[\d,]*(?:\.\d+)?\s*)?[a-z]+)?)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex StrengthAfterName();
}
