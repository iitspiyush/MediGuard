namespace MediGuard.Domain;

/// <summary>
/// A marketed medicine product. Medicines without an organisation belong to the shared
/// reference catalogue that brand screening compares against; medicines with one are
/// a hospital's private catalogue and are only visible to that organisation.
/// </summary>
public class Medicine
{
    public const int BrandNameMaxLength = 200;
    public const int DosageFormMaxLength = 100;
    public const int ManufacturerMaxLength = 200;
    public const int StrengthMaxLength = 100;
    public const int SourceCodeMaxLength = 32;
    public const int SourceDescriptionMaxLength = 300;

    private readonly List<MedicineIngredient> _ingredients = [];

    private Medicine() { }

    public Medicine(string brandName, string? dosageForm, string? manufacturer, int? organisationId, int? importBatchId = null)
    {
        BrandName = Guard.Required(brandName, BrandNameMaxLength, nameof(brandName));
        DosageForm = Guard.Optional(dosageForm, DosageFormMaxLength, nameof(dosageForm));
        Manufacturer = Guard.Optional(manufacturer, ManufacturerMaxLength, nameof(manufacturer));
        OrganisationId = organisationId;
        ImportBatchId = importBatchId;
        CreatedAt = DateTime.UtcNow;
    }

    /// <summary>
    /// A reference medicine loaded from an external drug dictionary, keeping the source's
    /// identifier and its full product description so the entry can be traced back to it.
    /// </summary>
    public static Medicine FromSource(
        string sourceCode, string? sourceDescription, string brandName, string? dosageForm, string? manufacturer, int importBatchId)
    {
        var medicine = new Medicine(brandName, dosageForm, manufacturer, organisationId: null, importBatchId);
        medicine.SourceCode = Guard.Required(sourceCode, SourceCodeMaxLength, nameof(sourceCode));
        medicine.SourceDescription = Guard.Optional(sourceDescription, SourceDescriptionMaxLength, nameof(sourceDescription));
        return medicine;
    }

    public int Id { get; private set; }
    public string BrandName { get; private set; } = "";
    public string? DosageForm { get; private set; }
    public string? Manufacturer { get; private set; }
    public int? OrganisationId { get; private set; }
    public int? ImportBatchId { get; private set; }
    public DateTime CreatedAt { get; private set; }

    /// <summary>The identifier in the source dictionary (e.g. an NRCeS brand identifier); null for entries made in MediGuard.</summary>
    public string? SourceCode { get; private set; }

    /// <summary>The source's full product description, e.g. "Pantocid 40 mg/vial powder for solution for injection".</summary>
    public string? SourceDescription { get; private set; }

    /// <summary>
    /// Set when the product leaves the catalogue (e.g. discontinued). Withdrawn medicines are
    /// excluded from new screenings and reviews but kept, because past results refer to them.
    /// </summary>
    public DateTime? WithdrawnAt { get; private set; }

    public IReadOnlyCollection<MedicineIngredient> Ingredients => _ingredients;

    public bool IsReferenceMedicine => OrganisationId is null;

    public void Withdraw() => WithdrawnAt ??= DateTime.UtcNow;

    public void Restore() => WithdrawnAt = null;

    /// <summary>Applies a newer release of the source record.</summary>
    public void UpdateFromSource(
        string? sourceDescription, string brandName, string? dosageForm, string? manufacturer, int importBatchId,
        IReadOnlyCollection<(Ingredient Ingredient, string? Strength)> ingredients)
    {
        ArgumentNullException.ThrowIfNull(ingredients);
        if (SourceCode is null)
            throw new InvalidOperationException($"{BrandName} was not loaded from a source dictionary.");

        SourceDescription = Guard.Optional(sourceDescription, SourceDescriptionMaxLength, nameof(sourceDescription));
        BrandName = Guard.Required(brandName, BrandNameMaxLength, nameof(brandName));
        DosageForm = Guard.Optional(dosageForm, DosageFormMaxLength, nameof(dosageForm));
        Manufacturer = Guard.Optional(manufacturer, ManufacturerMaxLength, nameof(manufacturer));
        ImportBatchId = importBatchId;

        // Lines are kept, changed or removed in place: removing and re-adding the same ingredient
        // would collide on the (medicine, ingredient) key before the change is saved.
        _ingredients.RemoveAll(line => !ingredients.Any(i => i.Ingredient.Id == line.IngredientId));
        foreach (var (ingredient, strength) in ingredients)
        {
            var line = _ingredients.FirstOrDefault(l => l.IngredientId == ingredient.Id);
            if (line is null)
                AddIngredient(ingredient, strength);
            else
                line.Strength = Guard.Optional(strength, StrengthMaxLength, nameof(strength));
        }
    }

    public void AddIngredient(Ingredient ingredient, string? strength)
    {
        ArgumentNullException.ThrowIfNull(ingredient);

        if (_ingredients.Any(i => ReferenceEquals(i.Ingredient, ingredient) || (ingredient.Id != 0 && i.IngredientId == ingredient.Id)))
            throw new InvalidOperationException($"{ingredient.Name} is already part of {BrandName}.");

        _ingredients.Add(new MedicineIngredient(ingredient, Guard.Optional(strength, StrengthMaxLength, nameof(strength))));
    }
}

public class MedicineIngredient
{
    private MedicineIngredient() { }

    internal MedicineIngredient(Ingredient ingredient, string? strength)
    {
        Ingredient = ingredient;
        IngredientId = ingredient.Id;
        Strength = strength;
    }

    public int MedicineId { get; private set; }
    public int IngredientId { get; private set; }
    public Ingredient? Ingredient { get; private set; }
    public string? Strength { get; internal set; }
}
