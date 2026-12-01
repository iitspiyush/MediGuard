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

public record UserListItem(string Id, string DisplayName, string Email, string? Organisation, IReadOnlyList<string> Roles, bool IsLockedOut);

public record CreateUserViewModel(UserFormModel Form, IReadOnlyList<OrganisationSummary> Organisations);
