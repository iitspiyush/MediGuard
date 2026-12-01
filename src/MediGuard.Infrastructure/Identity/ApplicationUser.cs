using MediGuard.Domain;
using Microsoft.AspNetCore.Identity;

namespace MediGuard.Infrastructure.Identity;

public class ApplicationUser : IdentityUser
{
    public const int DisplayNameMaxLength = 200;

    public string DisplayName { get; set; } = "";

    /// <summary>Null only for platform administrators, who belong to no organisation.</summary>
    public int? OrganisationId { get; set; }
    public Organisation? Organisation { get; set; }
}
