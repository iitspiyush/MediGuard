using System.Globalization;
using System.Security.Claims;
using MediGuard.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace MediGuard.Infrastructure.Identity;

/// <summary>
/// Adds the user's display name and organisation to their sign-in claims, so data isolation and
/// organisation-type policies work without a database lookup on every request.
/// </summary>
public class MediGuardClaimsPrincipalFactory(
    UserManager<ApplicationUser> userManager,
    RoleManager<IdentityRole> roleManager,
    IOptions<IdentityOptions> options,
    MediGuardDbContext db)
    : UserClaimsPrincipalFactory<ApplicationUser, IdentityRole>(userManager, roleManager, options)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        identity.AddClaim(new Claim(MediGuardClaimTypes.DisplayName, user.DisplayName));

        if (user.OrganisationId is int organisationId)
        {
            var organisation = await db.Organisations
                .Where(o => o.Id == organisationId)
                .Select(o => new { o.Type, o.Name })
                .SingleAsync();

            identity.AddClaim(new Claim(MediGuardClaimTypes.OrganisationId, organisationId.ToString(CultureInfo.InvariantCulture)));
            identity.AddClaim(new Claim(MediGuardClaimTypes.OrganisationType, organisation.Type.ToString()));
            identity.AddClaim(new Claim(MediGuardClaimTypes.OrganisationName, organisation.Name));
        }

        return identity;
    }
}
