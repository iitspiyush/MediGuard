namespace MediGuard.Domain;

public enum OrganisationType
{
    PharmaceuticalCompany = 1,
    Hospital = 2
}

public class Organisation
{
    public const int NameMaxLength = 200;

    private Organisation() { }

    public Organisation(string name, OrganisationType type)
    {
        Name = Guard.Required(name, NameMaxLength, nameof(name));
        Type = Enum.IsDefined(type) ? type : throw new ArgumentOutOfRangeException(nameof(type));
        CreatedAt = DateTime.UtcNow;
    }

    public int Id { get; private set; }
    public string Name { get; private set; } = "";
    public OrganisationType Type { get; private set; }
    public DateTime CreatedAt { get; private set; }
}
