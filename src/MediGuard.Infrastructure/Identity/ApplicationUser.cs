using MediGuard.Domain;
using Microsoft.AspNetCore.Identity;

namespace MediGuard.Infrastructure.Identity;

public class ApplicationUser : IdentityUser
{
    public const int DisplayNameMaxLength = 200;

    public string DisplayName { get; set; } = "";

    public int? OrganisationId { get; set; }
    public Organisation? Organisation { get; set; }
}
