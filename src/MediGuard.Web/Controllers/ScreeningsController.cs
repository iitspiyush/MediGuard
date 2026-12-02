using MediGuard.Application;
using MediGuard.Application.Screening;
using MediGuard.Web.Infrastructure;
using MediGuard.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediGuard.Web.Controllers;

[Authorize(Policy = Policies.ScreenBrands)]
public class ScreeningsController(ScreeningService screening) : Controller
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken) =>
        View(await screening.ListAsync(cancellationToken));

    public IActionResult Create() => View(new ScreeningFormModel());

    [HttpPost]
    public async Task<IActionResult> Create(ScreeningFormModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
            return View(model);

        var ingredients = (model.Ingredients ?? "")
            .Split([',', '+', ';', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        try
        {
            var id = await screening.ScreenAsync(
                new ScreeningInput(model.ProposedName, ingredients, model.DosageForm, model.Strength, model.Notes), cancellationToken);

            return RedirectToAction(nameof(Details), new { id });
        }
        catch (RequestValidationException ex)
        {
            ModelState.AddModelError(nameof(model.ProposedName), ex.Message);
            return View(model);
        }
    }

    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var report = await screening.GetReportAsync(id, cancellationToken);
        return report is null ? NotFound() : View(new ScreeningDetailsViewModel(report));
    }

    /// <summary>Records the company's assessment of one match (route id is the match id).</summary>
    [HttpPost]
    public async Task<IActionResult> Decide(int id, int screeningId, ScreeningDecisionFormModel model, CancellationToken cancellationToken)
    {
        string? error = null;
        if (ModelState.IsValid)
        {
            try
            {
                var recordedFor = await screening.RecordDecisionAsync(
                    id, new ScreeningDecisionInput(model.Outcome!.Value, model.Comment, model.Version), cancellationToken);
                if (recordedFor is null)
                    return NotFound();

                TempData["Message"] = "Assessment recorded.";
                return Redirect(Url.Action(nameof(Details), new { id = recordedFor })! + $"#match-{id}");
            }
            catch (RequestValidationException ex)
            {
                error = ex.Message;
            }
            catch (ConcurrencyConflictException ex)
            {
                error = ex.Message;
                // The page now shows the latest assessment; resubmitting is a decision made from it.
                model.Version = null;
            }
        }
        else
        {
            error = string.Join(" ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage));
        }

        var report = await screening.GetReportAsync(screeningId, cancellationToken);
        if (report is null || report.Matches.All(m => m.Id != id))
            return NotFound();

        model.Version ??= report.Matches.Single(m => m.Id == id).Version;
        return View(nameof(Details), new ScreeningDetailsViewModel(report, id, model, error));
    }
}
