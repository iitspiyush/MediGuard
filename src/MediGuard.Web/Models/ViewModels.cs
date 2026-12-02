using MediGuard.Application;
using MediGuard.Application.Administration;
using MediGuard.Application.Catalogue;
using MediGuard.Application.Reviews;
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
