namespace MediGuard.Domain;

/// <summary>An active pharmaceutical ingredient, e.g. Paracetamol. Names are unique.</summary>
public class Ingredient
{
    public const int NameMaxLength = 200;

    private Ingredient() { }

    public Ingredient(string name)
    {
        Name = Guard.Required(name, NameMaxLength, nameof(name));
    }

    public int Id { get; private set; }
    public string Name { get; private set; } = "";
}
