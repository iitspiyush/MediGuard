using MediGuard.Domain;
using Microsoft.EntityFrameworkCore;

namespace MediGuard.Application;

internal static class OrganisationAccess
{
    /// <summary>
    /// Returns the caller's organisation id, failing unless they belong to an organisation
    /// of the required type. Web policies check this too; this is the second line of defence.
    /// </summary>
    public static async Task<int> RequireAsync(
        IApplicationDbContext db, ICurrentUser currentUser, OrganisationType requiredType, CancellationToken cancellationToken)
    {
        if (currentUser.OrganisationId is not int organisationId || currentUser.UserId is null)
            throw new UnauthorizedAccessException("This action requires a member of an organisation.");

        var type = await db.Organisations
            .Where(o => o.Id == organisationId)
            .Select(o => (OrganisationType?)o.Type)
            .SingleOrDefaultAsync(cancellationToken);

        if (type != requiredType)
            throw new UnauthorizedAccessException($"This action is only available to {requiredType} organisations.");

        return organisationId;
    }
}
