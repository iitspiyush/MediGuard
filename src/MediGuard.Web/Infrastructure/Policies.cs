using MediGuard.Application;
using MediGuard.Domain;
using MediGuard.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;

namespace MediGuard.Web.Infrastructure;


public static class Policies
{
    public const string Administer = nameof(Administer);
    public const string ScreenBrands = nameof(ScreenBrands);
    public const string ManageCatalogue = nameof(ManageCatalogue);
    public const string ReviewPairs = nameof(ReviewPairs);

    public const string EditCatalogue = nameof(EditCatalogue);

    public static void Configure(AuthorizationOptions options)
    {
        options.AddPolicy(Administer, policy => policy.RequireRole(Roles.Administrator));

        options.AddPolicy(ScreenBrands, policy => policy
            .RequireRole(Roles.BrandScreener)
            .RequireClaim(MediGuardClaimTypes.OrganisationType, nameof(OrganisationType.PharmaceuticalCompany)));

        options.AddPolicy(ManageCatalogue, policy => policy
            .RequireRole(Roles.Pharmacist)
            .RequireClaim(MediGuardClaimTypes.OrganisationType, nameof(OrganisationType.Hospital)));

        options.AddPolicy(ReviewPairs, policy => policy
            .RequireRole(Roles.Pharmacist, Roles.Reviewer)
            .RequireClaim(MediGuardClaimTypes.OrganisationType, nameof(OrganisationType.Hospital)));

        options.AddPolicy(EditCatalogue, policy => policy.RequireAssertion(context =>
            context.User.IsInRole(Roles.Administrator)
            || (context.User.IsInRole(Roles.Pharmacist)
                && context.User.HasClaim(MediGuardClaimTypes.OrganisationType, nameof(OrganisationType.Hospital)))));

        options.FallbackPolicy = options.DefaultPolicy;
    }
}
