using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace MediGuard.Web.Infrastructure;

/// <summary>
/// Services re-check access and throw <see cref="UnauthorizedAccessException"/> when a
/// request gets past the policies; pages answer that with 403, not an error page.
/// </summary>
public sealed class ForbiddenExceptionFilter : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        if (context.Exception is UnauthorizedAccessException && !context.ExceptionHandled)
        {
            context.Result = new ForbidResult();
            context.ExceptionHandled = true;
        }
    }
}
