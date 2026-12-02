using MediGuard.Web.Infrastructure;
using MediGuard.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace MediGuard.Web.Api;

[Route("api/auth")]
public class AuthApiController(SignInManager<ApplicationUser> signInManager, ILogger<AuthApiController> logger) : ApiControllerBase
{
    /// <summary>
    /// Exchanges credentials for a bearer token (valid for one hour). Send it as
    /// "Authorization: Bearer {accessToken}" on other API calls.
    /// </summary>
    [AllowAnonymous, HttpPost("token"), EnableRateLimiting(RateLimits.SignIn)]
    public async Task<IActionResult> Token(TokenRequest request)
    {
        // The bearer handler writes the token response itself when sign-in succeeds.
        signInManager.AuthenticationScheme = SecurityServiceCollectionExtensions.BearerScheme;
        var result = await signInManager.PasswordSignInAsync(request.Email, request.Password, isPersistent: false, lockoutOnFailure: true);

        if (result.Succeeded)
        {
            logger.LogInformation("API token issued for {Email}.", request.Email);
            return new EmptyResult();
        }

        logger.LogWarning("API token refused for {Email} (locked out: {LockedOut}).", request.Email, result.IsLockedOut);
        return Problem(
            title: result.IsLockedOut ? "Account locked or disabled." : "Invalid email or password.",
            statusCode: StatusCodes.Status401Unauthorized);
    }
}
