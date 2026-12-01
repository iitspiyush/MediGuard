using System.Globalization;
using System.Security.Claims;
using MediGuard.Application;
using MediGuard.Infrastructure.Identity;

namespace MediGuard.Web.Infrastructure;

public class HttpCurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => httpContextAccessor.HttpContext?.User;

    public string? UserId => Principal?.FindFirstValue(ClaimTypes.NameIdentifier);

    public int? OrganisationId =>
        int.TryParse(Principal?.FindFirstValue(MediGuardClaimTypes.OrganisationId), NumberStyles.None, CultureInfo.InvariantCulture, out var id)
            ? id
            : null;

    public bool IsInRole(string role) => Principal?.IsInRole(role) ?? false;
}
