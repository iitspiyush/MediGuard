using System.Security.Claims;
using MediGuard.Application;
using MediGuard.Infrastructure.Identity;

namespace MediGuard.Web.Infrastructure;

/// <summary>
/// How the signed-in user is presented in the interface: name, email, role and where they
/// work. Built from the sign-in claims, so it needs no database access per request.
/// </summary>
public sealed record UserProfile(string DisplayName, string Email, string Role, string RoleLabel, string Scope, bool IsPlatformAdministrator)
{
    public string Initials => InitialsOf(DisplayName);

    /// <summary>Up to two initials for an avatar, e.g. "Dr. Vikram Iyer" → "DI".</summary>
    public static string InitialsOf(string name)
    {
        var words = name
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(word => char.IsLetter(word[0]))
            .ToList();
        return words.Count switch
        {
            0 => "?",
            1 => words[0][..1].ToUpperInvariant(),
            _ => $"{words[0][0]}{words[^1][0]}".ToUpperInvariant()
        };
    }

    public static UserProfile From(ClaimsPrincipal user)
    {
        var email = user.FindFirstValue(ClaimTypes.Email) ?? user.Identity?.Name ?? "";
        var displayName = user.FindFirstValue(MediGuardClaimTypes.DisplayName) is { Length: > 0 } name ? name : email;
        var role = Roles.All.FirstOrDefault(user.IsInRole) ?? "";
        var isAdministrator = role == Roles.Administrator;

        // Administrators belong to no organisation: they operate the platform itself.
        var scope = isAdministrator
            ? "MediGuard platform"
            : user.FindFirstValue(MediGuardClaimTypes.OrganisationName) ?? "Organisation";

        return new UserProfile(displayName, email, role, LabelFor(role), scope, isAdministrator);
    }

    public static string LabelFor(string role) => role switch
    {
        Roles.Administrator => "Platform Administrator",
        Roles.BrandScreener => "Brand Screener",
        Roles.Pharmacist => "Pharmacist",
        Roles.Reviewer => "Reviewer",
        _ => "No role"
    };
}
