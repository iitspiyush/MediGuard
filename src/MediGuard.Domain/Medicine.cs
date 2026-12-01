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

    public int Id { get; private set; }
    public string BrandName { get; private set; } = "";
    public string? DosageForm { get; private set; }
    public string? Manufacturer { get; private set; }
    public int? OrganisationId { get; private set; }
    public int? ImportBatchId { get; private set; }
    public DateTime CreatedAt { get; private set; }

    public IReadOnlyCollection<MedicineIngredient> Ingredients => _ingredients;

    public bool IsReferenceMedicine => OrganisationId is null;

    /// <summary>Label strength built from the composition, e.g. "500 mg + 125 mg".</summary>
    public string? Strength
    {
        get
        {
            var strengths = _ingredients
                .Where(i => i.Strength is not null)
                .OrderBy(i => i.Ingredient?.Name, StringComparer.OrdinalIgnoreCase)
                .Select(i => i.Strength)
                .ToList();

            return strengths.Count > 0 ? string.Join(" + ", strengths) : null;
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
    public string? Strength { get; private set; }
}
