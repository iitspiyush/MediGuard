namespace MediGuard.Application;

/// <summary>The signed-in user, as seen by application services and data isolation.</summary>
public interface ICurrentUser
{
    string? UserId { get; }

    /// <summary>Null for platform administrators and anonymous callers.</summary>
    int? OrganisationId { get; }

    bool IsInRole(string role);
}
