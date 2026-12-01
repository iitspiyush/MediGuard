using MediGuard.Application.Screening;
using MediGuard.Web.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediGuard.Web.Api;

[Route("api/screenings")]
[Authorize(Policy = Policies.ScreenBrands)]
public class ScreeningsApiController(ScreeningService screening) : ApiControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<ScreeningSummary>> List(CancellationToken cancellationToken) =>
        screening.ListAsync(cancellationToken);

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ScreeningReport>> Get(int id, CancellationToken cancellationToken) =>
        await screening.GetReportAsync(id, cancellationToken) is { } report ? report : NotFound();

    /// <summary>Screens a proposed brand name and returns the similarity report.</summary>
    [HttpPost]
    public async Task<ActionResult<ScreeningReport>> Create(ScreeningRequestBody body, CancellationToken cancellationToken)
    {
        var id = await screening.ScreenAsync(
            new ScreeningInput(body.ProposedName, body.Ingredients ?? [], body.DosageForm, body.Strength, body.Notes), cancellationToken);

        var report = await screening.GetReportAsync(id, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id }, report);
    }
}
