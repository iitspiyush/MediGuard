using MediGuard.Infrastructure.Identity;
using MediGuard.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using MediGuard.Web.Infrastructure;

namespace MediGuard.Web.Controllers;

public class AccountController(SignInManager<ApplicationUser> signInManager, ILogger<AccountController> logger) : Controller
{
    [AllowAnonymous]
    public IActionResult Login(string? returnUrl = null) => View(new LoginViewModel { ReturnUrl = returnUrl });

    [AllowAnonymous, HttpPost, EnableRateLimiting(RateLimits.SignIn)]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var result = await signInManager.PasswordSignInAsync(model.Email, model.Password, model.RememberMe, lockoutOnFailure: true);

        if (result.Succeeded)
        {
            logger.LogInformation("Sign-in succeeded for {Email}.", model.Email);
            return LocalRedirect(Url.IsLocalUrl(model.ReturnUrl) ? model.ReturnUrl : "/");
        }

        if (result.IsLockedOut)
        {
            logger.LogWarning("Sign-in blocked for locked-out account {Email}.", model.Email);
            ModelState.AddModelError("", "This account is locked or disabled. After repeated failed attempts, try again in 15 minutes; otherwise contact your administrator.");
        }
        else
        {
            logger.LogWarning("Sign-in failed for {Email}.", model.Email);
            ModelState.AddModelError("", "Invalid email or password.");
        }

        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        await signInManager.SignOutAsync();
        return RedirectToAction(nameof(Login));
    }

    [AllowAnonymous]
    public IActionResult AccessDenied() => View();
}
