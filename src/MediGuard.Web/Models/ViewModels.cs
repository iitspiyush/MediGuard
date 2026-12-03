using MediGuard.Application;
using MediGuard.Application.Administration;
using MediGuard.Application.Catalogue;
using MediGuard.Application.Reviews;
using MediGuard.Application.Auditing;
using MediGuard.Domain;

namespace MediGuard.Web.Models;

public record CatalogueIndexViewModel(
    CatalogueScope Scope, string? Search, PagedResult<MedicineSummary> Result, bool CanViewOrganisationCatalogue, bool CanEdit);

public record ReviewDetailsViewModel(ReviewDetails Review, PairStatus? StatusFilter);

public record PairViewModel(PairDetails Pair, DecisionFormModel Decision);

public record MedicineDetailsViewModel(MedicineDetails Medicine, bool CanEdit);

/// <summary>A screening report; when a decision failed, the form it came from is shown again with the error.</summary>
public record ScreeningDetailsViewModel(
    MediGuard.Application.Screening.ScreeningReport Report, int? FailedMatchId = null, ScreeningDecisionFormModel? FailedForm = null, string? Error = null);

public record CreateUserViewModel(UserFormModel Form, IReadOnlyList<OrganisationSummary> Organisations);

/// <summary>Placeholder shown when a list is empty, with an optional next step.</summary>
public record EmptyState(string Icon, string Title, string Text, string? ActionText = null, string? ActionUrl = null);

/// <summary>
/// The dashboard for the signed-in user. Exactly one of the role sections is filled,
/// and every figure comes from the same services the rest of the application uses.
/// </summary>
public record DashboardViewModel(
    MediGuard.Web.Infrastructure.UserProfile Profile,
    ScreenerDashboard? Screener = null,
    HospitalDashboard? Hospital = null,
    AdministratorDashboard? Administrator = null);

public record ScreenerDashboard(IReadOnlyList<MediGuard.Application.Screening.ScreeningSummary> Screenings, int ReferenceCount)
{
    public int AwaitingReview => Screenings.Count(s => s.Status == ScreeningStatus.AwaitingReview);
    public int NeedsDiscussion => Screenings.Count(s => s.Status == ScreeningStatus.NeedsDiscussion);
    public int MatchesToAssess => Screenings.Sum(s => s.PendingCount);
    public int Concerns => Screenings.Sum(s => s.ConcernCount);
}

public record HospitalDashboard(
    bool IsPharmacist, IReadOnlyList<ReviewSummary> Reviews, int CatalogueCount, int ReferenceCount, IReadOnlyList<ImportSummary> Imports)
{
    /// <summary>The newest finished review: the one whose pairs are being worked through.</summary>
    public ReviewSummary? LatestCompleted => Reviews.FirstOrDefault(r => r.Status == ReviewRunStatus.Completed);

    public ReviewSummary? Active => Reviews.FirstOrDefault(r => r.Status is ReviewRunStatus.Queued or ReviewRunStatus.Running);

    public ReviewSummary? LatestFailed => Reviews.FirstOrDefault()?.Status == ReviewRunStatus.Failed ? Reviews[0] : null;
}

public record AdministratorDashboard(
    IReadOnlyList<OrganisationSummary> Organisations,
    IReadOnlyList<MediGuard.Infrastructure.Identity.UserSummary> Users,
    int ReferenceCount,
    IReadOnlyList<AuditEntrySummary> RecentActivity,
    IReadOnlyList<ImportSummary> Imports)
{
    public IEnumerable<MediGuard.Infrastructure.Identity.UserSummary> OrganisationUsers => Users.Where(u => u.Organisation is not null);

    public IReadOnlyList<OrganisationSummary> OrganisationsWithoutUsers =>
        Organisations.Where(o => !Users.Any(u => u.Organisation == o.Name && !u.IsDisabled)).ToList();
}

/// <summary>A headline figure on a dashboard; links to the page that lists what it counts.</summary>
public record StatCard(string Label, int Value, string Hint, string Icon, string Tone = "", string? Url = null);
