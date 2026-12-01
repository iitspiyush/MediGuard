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
        return report is null ? NotFound() : View(report);
    }
}
