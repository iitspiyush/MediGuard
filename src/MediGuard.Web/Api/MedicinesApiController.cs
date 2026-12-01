using MediGuard.Application;
using MediGuard.Application.Catalogue;
using Microsoft.AspNetCore.Mvc;

namespace MediGuard.Web.Api;

[Route("api/medicines")]
public class MedicinesApiController(CatalogueService catalogue) : ApiControllerBase
{
    [HttpGet]
    public Task<PagedResult<MedicineSummary>> Search(
        CatalogueScope scope = CatalogueScope.Reference, string? search = null, int page = 1, int pageSize = 25,
        CancellationToken cancellationToken = default) =>
        catalogue.SearchAsync(scope, search, page, pageSize, cancellationToken);

    [HttpGet("{id:int}")]
    public async Task<ActionResult<MedicineDetails>> Get(int id, CancellationToken cancellationToken) =>
        await catalogue.GetAsync(id, cancellationToken) is { } medicine ? medicine : NotFound();
}
