using MediGuard.Application;
using MediGuard.Application.Reviews;
using MediGuard.Domain;
using MediGuard.Web.Infrastructure;
using MediGuard.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediGuard.Web.Controllers;

[Authorize(Policy = Policies.ReviewPairs)]
public class ReviewsController(CatalogueReviewService reviews) : Controller
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken) =>
        View(await reviews.ListAsync(cancellationToken));

    [Authorize(Policy = Policies.ManageCatalogue), HttpPost]
    public async Task<IActionResult> Run(CancellationToken cancellationToken)
    {
        try
        {
            var id = await reviews.RunAsync(cancellationToken);
            return RedirectToAction(nameof(Details), new { id });
        }
        catch (RequestValidationException ex)
        {
            TempData["Error"] = ex.Message;
            return RedirectToAction(nameof(Index));
        }
    }

    public async Task<IActionResult> Details(int id, PairStatus? status, CancellationToken cancellationToken)
    {
        var review = await reviews.GetAsync(id, status, cancellationToken);
        return review is null ? NotFound() : View(new ReviewDetailsViewModel(review, status));
    }

    public async Task<IActionResult> Pair(int id, CancellationToken cancellationToken)
    {
        var pair = await reviews.GetPairAsync(id, cancellationToken);
        return pair is null ? NotFound() : View(new PairViewModel(pair, new DecisionFormModel()));
    }

    [HttpPost]
    public async Task<IActionResult> Decide(int id, [Bind(Prefix = "Decision")] DecisionFormModel model, CancellationToken cancellationToken)
    {
        if (ModelState.IsValid)
        {
            try
            {
                var recorded = await reviews.RecordDecisionAsync(id, new DecisionInput(model.Outcome!.Value, model.Comment, model.Mitigation), cancellationToken);
                if (!recorded)
                    return NotFound();

                TempData["Message"] = "Decision recorded.";
                return RedirectToAction(nameof(Pair), new { id });
            }
            catch (RequestValidationException ex)
            {
                ModelState.AddModelError("", ex.Message);
            }
        }

        var pair = await reviews.GetPairAsync(id, cancellationToken);
        return pair is null ? NotFound() : View(nameof(Pair), new PairViewModel(pair, model));
    }
}
