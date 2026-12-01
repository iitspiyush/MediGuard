namespace MediGuard.Domain;

/// <summary>An append-only record of a significant action, for accountability and traceability.</summary>
public class AuditEntry
{
    public const int ActionMaxLength = 100;
    public const int EntityTypeMaxLength = 100;
    public const int EntityIdMaxLength = 100;
    public const int DetailsMaxLength = 4000;

    private AuditEntry() { }

    public AuditEntry(string? userId, int? organisationId, string action, string entityType, string entityId, string? details)
    {
        UserId = userId;
        OrganisationId = organisationId;
        Action = Guard.Required(action, ActionMaxLength, nameof(action));
        EntityType = Guard.Required(entityType, EntityTypeMaxLength, nameof(entityType));
        EntityId = Guard.Required(entityId, EntityIdMaxLength, nameof(entityId));
        Details = Guard.Optional(details, DetailsMaxLength, nameof(details));
        OccurredAt = DateTime.UtcNow;
    }

    public long Id { get; private set; }
    public string? UserId { get; private set; }
    public int? OrganisationId { get; private set; }
    public string Action { get; private set; } = "";
    public string EntityType { get; private set; } = "";
    public string EntityId { get; private set; } = "";
    public string? Details { get; private set; }
    public DateTime OccurredAt { get; private set; }
}
