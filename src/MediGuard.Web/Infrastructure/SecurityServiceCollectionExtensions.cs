using MediGuard.Infrastructure.Identity;
using MediGuard.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;

namespace MediGuard.Web.Infrastructure;

public static class SecurityServiceCollectionExtensions
{
    /// <summary>Same value as IdentityConstants.BearerScheme, but usable in attributes.</summary>
    public const string BearerScheme = "Identity.Bearer";

    public static IServiceCollection AddMediGuardSecurity(this IServiceCollection services)
    {
        services
            .AddIdentity<ApplicationUser, IdentityRole>(options =>
            {
                options.Password.RequiredLength = 10;
                options.User.RequireUniqueEmail = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddEntityFrameworkStores<MediGuardDbContext>()
            .AddClaimsPrincipalFactory<MediGuardClaimsPrincipalFactory>()
            .AddDefaultTokenProviders();

        // Sessions re-check the account every five minutes, so a disabled user is signed out promptly.
        services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.FromMinutes(5));

        services.ConfigureApplicationCookie(options =>
        {
            options.LoginPath = "/Account/Login";
            options.AccessDeniedPath = "/Account/AccessDenied";
            options.Cookie.Name = "MediGuard.Auth";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.ExpireTimeSpan = TimeSpan.FromHours(8);
            options.SlidingExpiration = true;
        });

        // The API accepts bearer tokens only, never the cookie, so API endpoints are not
        // exposed to cross-site request forgery through a browser session.
        services.AddAuthentication()
            .AddBearerToken(BearerScheme, options => options.BearerTokenExpiration = TimeSpan.FromHours(1));

        services.AddAuthorization(Policies.Configure);

        return services;
    }
}
