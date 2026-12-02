using MediGuard.Application;
using MediGuard.Application.Administration;
using MediGuard.Application.Auditing;
using MediGuard.Infrastructure.Identity;
using MediGuard.Web.Infrastructure;
using MediGuard.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediGuard.Web.Controllers;

[Authorize(Policy = Policies.Administer)]
public class AdminController(OrganisationService organisations, UserAdministration users, AuditLog audit) : Controller
{
    private const int AuditPageSize = 50;

    public async Task<IActionResult> Organisations(CancellationToken cancellationToken)
    {
        ViewBag.Form = new OrganisationFormModel();
        return View(await organisations.ListAsync(cancellationToken));
    }

    [HttpPost]
    public async Task<IActionResult> CreateOrganisation(OrganisationFormModel model, CancellationToken cancellationToken)
    {
        if (ModelState.IsValid)
        {
            try
            {
                await organisations.CreateAsync(model.Name, model.Type!.Value, cancellationToken);
                TempData["Message"] = $"{model.Name} was created.";
                return RedirectToAction(nameof(Organisations));
            }
            catch (RequestValidationException ex)
            {
                ModelState.AddModelError("", ex.Message);
            }
        }

        ViewBag.Form = model;
        return View(nameof(Organisations), await organisations.ListAsync(cancellationToken));
    }

    public async Task<IActionResult> Users(CancellationToken cancellationToken) =>
        View(await users.ListAsync(cancellationToken));

    public async Task<IActionResult> CreateUser(CancellationToken cancellationToken) =>
        View(new CreateUserViewModel(new UserFormModel(), await organisations.ListAsync(cancellationToken)));

    [HttpPost]
    public async Task<IActionResult> CreateUser([Bind(Prefix = "Form")] UserFormModel model, CancellationToken cancellationToken)
    {
        if (ModelState.IsValid)
        {
            try
            {
                await users.CreateAsync(
                    new NewUser(model.Email, model.DisplayName, model.Password, model.OrganisationId!.Value, model.Role), cancellationToken);
                TempData["Message"] = $"{model.DisplayName.Trim()} can now sign in.";
                return RedirectToAction(nameof(Users));
            }
            catch (RequestValidationException ex)
            {
                ModelState.AddModelError("", ex.Message);
            }
        }

        return View(new CreateUserViewModel(model, await organisations.ListAsync(cancellationToken)));
    }

    [HttpPost]
    public Task<IActionResult> DisableUser(string id, CancellationToken cancellationToken) => SetDisabled(id, true, cancellationToken);

    [HttpPost]
    public Task<IActionResult> EnableUser(string id, CancellationToken cancellationToken) => SetDisabled(id, false, cancellationToken);

    public async Task<IActionResult> Audit(string? filter, int page = 1, CancellationToken cancellationToken = default)
    {
        ViewBag.ActionFilter = filter;
        return View(await audit.SearchAsync(filter, page, AuditPageSize, cancellationToken));
    }

    private async Task<IActionResult> SetDisabled(string id, bool disabled, CancellationToken cancellationToken)
    {
        try
        {
            if (!await users.SetDisabledAsync(id, disabled, cancellationToken))
                return NotFound();
            TempData["Message"] = disabled ? "The account is disabled and can no longer sign in." : "The account is enabled.";
        }
        catch (RequestValidationException ex)
        {
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction(nameof(Users));
    }
}
