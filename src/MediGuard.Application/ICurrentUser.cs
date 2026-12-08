namespace MediGuard.Application;

public interface ICurrentUser
{
    string? UserId { get; }

    int? OrganisationId { get; }

    bool IsInRole(string role);
}
