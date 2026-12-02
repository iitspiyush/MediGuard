using MediGuard.Application;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;

namespace MediGuard.Web.Api;

/// <summary>
/// Maps application exceptions that describe a caller mistake to problem-details responses.
/// Anything else is left to the global error handler as a genuine failure.
/// </summary>
public sealed class ApiExceptionFilterAttribute : ExceptionFilterAttribute
{
    public override void OnException(ExceptionContext context)
    {
        var (status, title) = context.Exception switch
        {
            RequestValidationException e => (StatusCodes.Status400BadRequest, e.Message),
            ConcurrencyConflictException e => (StatusCodes.Status409Conflict, e.Message),
            UnauthorizedAccessException => (StatusCodes.Status403Forbidden, "You do not have access to this action."),
            _ => (0, null)
        };

        if (status == 0)
            return;

        var problems = context.HttpContext.RequestServices.GetRequiredService<ProblemDetailsFactory>();
        context.Result = new ObjectResult(problems.CreateProblemDetails(context.HttpContext, status, title)) { StatusCode = status };
        context.ExceptionHandled = true;
    }
}
