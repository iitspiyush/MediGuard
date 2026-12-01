using MediGuard.Web.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace MediGuard.Web.Api;

/// <summary>
/// API endpoints authenticate with bearer tokens only. Because browser cookies are never
/// accepted here, antiforgery tokens are unnecessary and are not required.
/// </summary>
[ApiController]
[Authorize(AuthenticationSchemes = SecurityServiceCollectionExtensions.BearerScheme)]
[IgnoreAntiforgeryToken]
[ApiExceptionFilter]
public abstract class ApiControllerBase : ControllerBase;
