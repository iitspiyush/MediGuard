using System.Diagnostics;
using MediGuard.Application;
using MediGuard.Application.Administration;
using MediGuard.Application.Auditing;
using MediGuard.Application.Catalogue;
using MediGuard.Application.Reviews;
using MediGuard.Application.Screening;
using MediGuard.Infrastructure.Identity;
using MediGuard.Web.Infrastructure;
using MediGuard.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediGuard.Web.Controllers;

public class HomeController(
    IAuthorizationService authorization,
    CatalogueService catalogue,
    ScreeningService screenings,
    CatalogueReviewService reviews,
    OrganisationService organisations,
    UserAdministration users,
    AuditLog audit) : Controller
{
    private const int RecentActivityCount = 6;

    /// <summary>A dashboard for the user's role; each role only queries the data it is allowed to see.</summary>
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var profile = UserProfile.From(User);

        if ((await authorization.AuthorizeAsync(User, Policies.Administer)).Succeeded)
        {
            return View(new DashboardViewModel(profile, Administrator: new AdministratorDashboard(
                await organisations.ListAsync(cancellationToken),
                await users.ListAsync(cancellationToken),
                await CountAsync(CatalogueScope.Reference, cancellationToken),
                (await audit.SearchAsync(null, 1, RecentActivityCount, cancellationToken)).Items,
                await catalogue.ListImportsAsync(cancellationToken))));
        }

        if ((await authorization.AuthorizeAsync(User, Policies.ScreenBrands)).Succeeded)
        {
            return View(new DashboardViewModel(profile, Screener: new ScreenerDashboard(
                await screenings.ListAsync(cancellationToken),
                await CountAsync(CatalogueScope.Reference, cancellationToken))));
        }

        if ((await authorization.AuthorizeAsync(User, Policies.ReviewPairs)).Succeeded)
        {
            var isPharmacist = (await authorization.AuthorizeAsync(User, Policies.ManageCatalogue)).Succeeded;
            return View(new DashboardViewModel(profile, Hospital: new HospitalDashboard(
                isPharmacist,
                await reviews.ListAsync(cancellationToken),
                await CountAsync(CatalogueScope.Organisation, cancellationToken),
                await CountAsync(CatalogueScope.Reference, cancellationToken),
                isPharmacist ? await catalogue.ListImportsAsync(cancellationToken) : [])));
        }

        // A user whose role does not fit their organisation type has no workflow to show.
        return View(new DashboardViewModel(profile));
    }

    [AllowAnonymous]
    public IActionResult About() => View();

    [AllowAnonymous, ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() =>
        View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });

    [AllowAnonymous, ActionName("StatusCode")]
    public IActionResult StatusCodePage(int code) => View("StatusCode", code);

    private async Task<int> CountAsync(CatalogueScope scope, CancellationToken cancellationToken) =>
        (await catalogue.SearchAsync(scope, null, 1, 1, cancellationToken)).TotalCount;
}
