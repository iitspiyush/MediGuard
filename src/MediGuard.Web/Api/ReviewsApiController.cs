using MediGuard.Application.Reviews;
using MediGuard.Domain;
using MediGuard.Web.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediGuard.Web.Api;

[Route("api")]
[Authorize(Policy = Policies.ReviewPairs)]
public class ReviewsApiController(CatalogueReviewService reviews) : ApiControllerBase
{
    [HttpGet("reviews")]
    public Task<IReadOnlyList<ReviewSummary>> List(CancellationToken cancellationToken) =>
        reviews.ListAsync(cancellationToken);

    [HttpGet("reviews/{id:int}")]
    public async Task<ActionResult<ReviewDetails>> Get(
        int id, PairStatus? status, int page = 1, int pageSize = 50, CancellationToken cancellationToken = default) =>
        await reviews.GetAsync(id, status, page, pageSize, cancellationToken) is { } review ? review : NotFound();

    /// <summary>
    /// Queues LASA detection over the caller's hospital catalogue. Returns 202 with the review;
    /// poll its Location until <c>status</c> is Completed or Failed.
    /// </summary>
    [HttpPost("reviews"), Authorize(Policy = Policies.ManageCatalogue)]
    public async Task<ActionResult<ReviewDetails>> Run(CancellationToken cancellationToken)
    {
        var id = await reviews.RequestAsync(cancellationToken);
        return AcceptedAtAction(nameof(Get), new { id }, await reviews.GetAsync(id, null, 1, 50, cancellationToken));
    }

    [HttpGet("pairs/{id:int}")]
    public async Task<ActionResult<PairDetails>> GetPair(int id, CancellationToken cancellationToken) =>
        await reviews.GetPairAsync(id, cancellationToken) is { } pair ? pair : NotFound();

    [HttpPost("pairs/{id:int}/decisions")]
    public async Task<ActionResult<PairDetails>> Decide(int id, DecisionRequestBody body, CancellationToken cancellationToken)
    {
        var recorded = await reviews.RecordDecisionAsync(id, new DecisionInput(body.Outcome!.Value, body.Comment, body.Mitigation, body.ExpectedVersion), cancellationToken);
        if (!recorded)
            return NotFound();

        return await reviews.GetPairAsync(id, cancellationToken) is { } pair ? pair : NotFound();
    }
}
