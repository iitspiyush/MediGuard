using MediGuard.Application;
using MediGuard.Application.Catalogue;
using MediGuard.Domain;
using MediGuard.Infrastructure.Identity;
using MediGuard.Web.Infrastructure;
using MediGuard.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediGuard.Web.Controllers;

public class CatalogueController(CatalogueService catalogue, IAuthorizationService authorization) : Controller
{
    private const int PageSize = 25;

    public async Task<IActionResult> Index(CatalogueScope? scope, string? search, int page = 1, CancellationToken cancellationToken = default)
    {
        // Hospitals work mainly on their own catalogue, so it is their default view.
        var isHospital = User.HasClaim(MediGuardClaimTypes.OrganisationType, nameof(OrganisationType.Hospital));
        var selected = isHospital ? scope ?? CatalogueScope.Organisation : CatalogueScope.Reference;

        var result = await catalogue.SearchAsync(selected, search, page, PageSize, cancellationToken);
        var canEdit = (await authorization.AuthorizeAsync(User, Policies.EditCatalogue)).Succeeded;

        return View(new CatalogueIndexViewModel(selected, search, result, isHospital, canEdit));
    }

    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var medicine = await catalogue.GetAsync(id, cancellationToken);
        if (medicine is null)
            return NotFound();

        // Administrators edit the reference catalogue, pharmacists their own hospital's.
        var canEdit = (await authorization.AuthorizeAsync(User, Policies.EditCatalogue)).Succeeded
                      && medicine.IsReference == User.IsInRole(Roles.Administrator);
        return View(new MedicineDetailsViewModel(medicine, canEdit));
    }

    [Authorize(Policy = Policies.EditCatalogue), HttpPost]
    public Task<IActionResult> Withdraw(int id, CancellationToken cancellationToken) => SetWithdrawn(id, true, cancellationToken);

    [Authorize(Policy = Policies.EditCatalogue), HttpPost]
    public Task<IActionResult> Restore(int id, CancellationToken cancellationToken) => SetWithdrawn(id, false, cancellationToken);

    private async Task<IActionResult> SetWithdrawn(int id, bool withdrawn, CancellationToken cancellationToken)
    {
        if (!await catalogue.SetWithdrawnAsync(id, withdrawn, cancellationToken))
            return NotFound();

        TempData["Message"] = withdrawn
            ? "Medicine withdrawn. It is kept for history but excluded from new screenings and reviews."
            : "Medicine restored to the catalogue.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [Authorize(Policy = Policies.EditCatalogue)]
    public IActionResult Create() => View(new MedicineFormModel());

    [Authorize(Policy = Policies.EditCatalogue), HttpPost]
    public async Task<IActionResult> Create(MedicineFormModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
            return View(model);

        var ingredients = CatalogueCsvParser.ParseIngredients(model.Ingredients.Replace('\n', '+'));

        try
        {
            var id = await catalogue.AddMedicineAsync(
                new NewMedicine(model.BrandName, model.DosageForm, model.Manufacturer, ingredients), cancellationToken);

            TempData["Message"] = $"{model.BrandName} was added to the catalogue.";
            return RedirectToAction(nameof(Details), new { id });
        }
        catch (Exception ex) when (ex is RequestValidationException or ConcurrencyConflictException)
        {
            ModelState.AddModelError("", ex.Message);
            return View(model);
        }
    }

    [Authorize(Policy = Policies.EditCatalogue)]
    public IActionResult Import() => View(new ImportFormModel());

    [Authorize(Policy = Policies.EditCatalogue), HttpPost]
    [RequestSizeLimit(ImportFormModel.MaxFileBytes + 64 * 1024)]
    public async Task<IActionResult> Import(ImportFormModel model, CancellationToken cancellationToken)
    {
        if (model.File is { } file)
        {
            if (!Path.GetExtension(file.FileName).Equals(".csv", StringComparison.OrdinalIgnoreCase))
                ModelState.AddModelError(nameof(model.File), "Upload a .csv file.");
            else if (file.Length is 0 or > ImportFormModel.MaxFileBytes)
                ModelState.AddModelError(nameof(model.File), "The file must be between 1 byte and 2 MB.");
        }

        if (!ModelState.IsValid)
            return View(model);

        try
        {
            await using var stream = model.File!.OpenReadStream();
            var summary = await catalogue.ImportCsvAsync(stream, model.File.FileName, model.SourceName, cancellationToken);
            return View("ImportResult", summary);
        }
        catch (Exception ex) when (ex is RequestValidationException or ConcurrencyConflictException)
        {
            ModelState.AddModelError("", ex.Message);
            return View(model);
        }
    }

    [Authorize(Policy = Policies.EditCatalogue)]
    public async Task<IActionResult> Imports(CancellationToken cancellationToken) =>
        View(await catalogue.ListImportsAsync(cancellationToken));
}
