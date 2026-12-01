using MediGuard.Application;
using MediGuard.Application.Administration;
using MediGuard.Application.Auditing;
using MediGuard.Domain;
using MediGuard.Infrastructure.Identity;
using MediGuard.Web.Infrastructure;
using MediGuard.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MediGuard.Web.Controllers;

[Authorize(Policy = Policies.Administer)]
public class AdminController(
    OrganisationService organisations,
    UserManager<ApplicationUser> userManager,
    IApplicationDbContext db,
    AuditLog audit) : Controller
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

    public async Task<IActionResult> Users(CancellationToken cancellationToken)
    {
        var users = await userManager.Users
            .AsNoTracking()
            .Include(u => u.Organisation)
            .OrderBy(u => u.Organisation!.Name)
            .ThenBy(u => u.DisplayName)
            .ToListAsync(cancellationToken);

        var items = new List<UserListItem>();
        foreach (var user in users)
        {
            var roles = await userManager.GetRolesAsync(user);
            items.Add(new UserListItem(
                user.Id, user.DisplayName, user.Email ?? "", user.Organisation?.Name, roles.ToList(),
                user.LockoutEnd > DateTimeOffset.UtcNow));
        }

        return View(items);
    }

    public async Task<IActionResult> CreateUser(CancellationToken cancellationToken) =>
        View(new CreateUserViewModel(new UserFormModel(), await organisations.ListAsync(cancellationToken)));

    [HttpPost]
    public async Task<IActionResult> CreateUser([Bind(Prefix = "Form")] UserFormModel model, CancellationToken cancellationToken)
    {
        var organisationList = await organisations.ListAsync(cancellationToken);
        var organisation = organisationList.SingleOrDefault(o => o.Id == model.OrganisationId);

        if (organisation is null)
            ModelState.AddModelError("Form.OrganisationId", "Choose an organisation.");
        else if (!RoleFitsOrganisation(model.Role, organisation.Type))
            ModelState.AddModelError("Form.Role", $"The {model.Role} role is not available to a {organisation.Type} organisation.");

        if (!ModelState.IsValid)
            return View(new CreateUserViewModel(model, organisationList));

        var user = new ApplicationUser
        {
            UserName = model.Email,
            Email = model.Email,
            EmailConfirmed = true,
            DisplayName = model.DisplayName.Trim(),
            OrganisationId = organisation!.Id
        };

        var result = await userManager.CreateAsync(user, model.Password);
        if (result.Succeeded)
            result = await userManager.AddToRoleAsync(user, model.Role);

        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
                ModelState.AddModelError("", error.Description);
            return View(new CreateUserViewModel(model, organisationList));
        }

        audit.Record("User.Created", "User", user.Id, $"{user.Email} as {model.Role} in {organisation.Name}.");
        await db.SaveChangesAsync(cancellationToken);

        TempData["Message"] = $"{user.DisplayName} can now sign in.";
        return RedirectToAction(nameof(Users));
    }

    public async Task<IActionResult> Audit(string? filter, int page = 1, CancellationToken cancellationToken = default)
    {
        ViewBag.ActionFilter = filter;
        return View(await audit.SearchAsync(filter, page, AuditPageSize, cancellationToken));
    }

    // Organisation users never get the administrator role; platform administrators are seeded.
    private static bool RoleFitsOrganisation(string role, OrganisationType type) => (role, type) switch
    {
        (Roles.BrandScreener, OrganisationType.PharmaceuticalCompany) => true,
        (Roles.Pharmacist or Roles.Reviewer, OrganisationType.Hospital) => true,
        _ => false
    };
}
