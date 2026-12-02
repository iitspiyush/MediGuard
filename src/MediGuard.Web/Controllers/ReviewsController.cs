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
            var id = await reviews.RequestAsync(cancellationToken);
            TempData["Message"] = "The review is queued. This page updates when it finishes.";
            return RedirectToAction(nameof(Details), new { id });
        }
        catch (RequestValidationException ex)
        {
            TempData["Error"] = ex.Message;
            return RedirectToAction(nameof(Index));
        }
    }

    private const int PairsPerPage = 50;

    public async Task<IActionResult> Details(int id, PairStatus? status, int page = 1, CancellationToken cancellationToken = default)
    {
        var review = await reviews.GetAsync(id, status, page, PairsPerPage, cancellationToken);
        return review is null ? NotFound() : View(new ReviewDetailsViewModel(review, status));
    }

    public async Task<IActionResult> Pair(int id, CancellationToken cancellationToken)
    {
        var pair = await reviews.GetPairAsync(id, cancellationToken);
        return pair is null ? NotFound() : View(new PairViewModel(pair, new DecisionFormModel { Version = pair.Version }));
    }

    [HttpPost]
    public async Task<IActionResult> Decide(int id, [Bind(Prefix = "Decision")] DecisionFormModel model, CancellationToken cancellationToken)
    {
        if (ModelState.IsValid)
        {
            try
            {
                var recorded = await reviews.RecordDecisionAsync(
                    id, new DecisionInput(model.Outcome!.Value, model.Comment, model.Mitigation, model.Version), cancellationToken);
                if (!recorded)
                    return NotFound();

                TempData["Message"] = "Decision recorded.";
                return RedirectToAction(nameof(Pair), new { id });
            }
            catch (RequestValidationException ex)
            {
                ModelState.AddModelError("", ex.Message);
            }
            catch (ConcurrencyConflictException ex)
            {
                ModelState.AddModelError("", ex.Message);
                // The page now shows the latest decision; resubmitting is a decision made from it.
                ModelState.Remove("Decision.Version");
                model.Version = null;
            }
        }

        var pair = await reviews.GetPairAsync(id, cancellationToken);
        if (pair is null)
            return NotFound();

        model.Version ??= pair.Version;
        return View(nameof(Pair), new PairViewModel(pair, model));
    }
}
