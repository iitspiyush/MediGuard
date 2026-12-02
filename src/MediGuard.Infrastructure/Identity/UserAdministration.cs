using MediGuard.Application;
using MediGuard.Application.Auditing;
using MediGuard.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MediGuard.Infrastructure.Identity;

public sealed record UserSummary(
    string Id, string DisplayName, string Email, string? Organisation, IReadOnlyList<string> Roles, bool IsDisabled, bool IsLockedOut);

public sealed record NewUser(string Email, string DisplayName, string Password, int OrganisationId, string Role);

/// <summary>Platform administrators' management of organisation user accounts.</summary>
public class UserAdministration(
    UserManager<ApplicationUser> userManager, MediGuardDbContext db, ICurrentUser currentUser, AuditLog audit)
{
    public async Task<IReadOnlyList<UserSummary>> ListAsync(CancellationToken cancellationToken = default)
    {
        RequireAdministrator();

        var users = await db.Users
            .AsNoTracking()
            .Include(u => u.Organisation)
            .OrderBy(u => u.Organisation!.Name)
            .ThenBy(u => u.DisplayName)
            .ToListAsync(cancellationToken);

        var rolesByUser = await (
                from userRole in db.UserRoles
                join role in db.Roles on userRole.RoleId equals role.Id
                select new { userRole.UserId, role.Name })
            .ToListAsync(cancellationToken);

        var now = DateTimeOffset.UtcNow;
        return users
            .Select(u => new UserSummary(
                u.Id, u.DisplayName, u.Email ?? "", u.Organisation?.Name,
                rolesByUser.Where(r => r.UserId == u.Id).Select(r => r.Name!).Order().ToList(),
                u.LockoutEnd == DateTimeOffset.MaxValue,
                u.LockoutEnd > now && u.LockoutEnd != DateTimeOffset.MaxValue))
            .ToList();
    }

    /// <summary>Creates the account, its role and the audit entry together, or none of them.</summary>
    public async Task<string> CreateAsync(NewUser input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        RequireAdministrator();

        var organisation = await db.Organisations.AsNoTracking().SingleOrDefaultAsync(o => o.Id == input.OrganisationId, cancellationToken)
            ?? throw new RequestValidationException("Choose an organisation.");
        if (!Roles.FitsOrganisation(input.Role, organisation.Type))
            throw new RequestValidationException($"The {input.Role} role is not available to a {organisation.Type} organisation.");

        var user = new ApplicationUser
        {
            UserName = input.Email.Trim(),
            Email = input.Email.Trim(),
            EmailConfirmed = true,
            DisplayName = input.DisplayName.Trim(),
            OrganisationId = organisation.Id
        };

        await db.ExecuteInTransactionAsync(async _ =>
        {
            Check(await userManager.CreateAsync(user, input.Password));
            Check(await userManager.AddToRoleAsync(user, input.Role));
            audit.Record("User.Created", "User", user.Id, $"{user.Email} as {input.Role} in {organisation.Name}.");
            await db.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

        return user.Id;
    }

    /// <summary>
    /// Disables or re-enables sign-in. Disabling also changes the security stamp, so existing
    /// browser sessions end at their next validation (within five minutes).
    /// </summary>
    public async Task<bool> SetDisabledAsync(string userId, bool disabled, CancellationToken cancellationToken = default)
    {
        RequireAdministrator();
        if (userId == currentUser.UserId)
            throw new RequestValidationException("You cannot disable your own account.");

        var user = await userManager.FindByIdAsync(userId);
        if (user is null)
            return false;

        await db.ExecuteInTransactionAsync(async _ =>
        {
            Check(await userManager.SetLockoutEnabledAsync(user, true));
            Check(await userManager.SetLockoutEndDateAsync(user, disabled ? DateTimeOffset.MaxValue : null));
            if (disabled)
                Check(await userManager.UpdateSecurityStampAsync(user));
            else
                Check(await userManager.ResetAccessFailedCountAsync(user));

            audit.Record(disabled ? "User.Disabled" : "User.Enabled", "User", user.Id, user.Email);
            await db.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

        return true;
    }

    private void RequireAdministrator()
    {
        if (!currentUser.IsInRole(Roles.Administrator))
            throw new UnauthorizedAccessException("Only administrators can manage users.");
    }

    // Identity reports failures as results; inside the transaction they must abort it.
    private static void Check(IdentityResult result)
    {
        if (!result.Succeeded)
            throw new RequestValidationException(string.Join(" ", result.Errors.Select(e => e.Description)));
    }
}
